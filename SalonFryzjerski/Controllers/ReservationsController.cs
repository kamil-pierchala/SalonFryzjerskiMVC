using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SalonFryzjerski.Data;
using SalonFryzjerski.Models;

namespace SalonFryzjerski.Controllers;

[Authorize]
public class ReservationsController : Controller
{
    private readonly ApplicationDbContext _context;

    public ReservationsController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        var reservations = await _context.Reservations
            .Include(r => r.Service)
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.Date)
            .ToListAsync();

        return View(reservations);
    }

    [HttpGet]
    public async Task<IActionResult> GetAvailableSlots(int serviceId, int? includeSlotId = null)
    {
        var now = DateTime.Now;

        var slots = await _context.AvailableSlots
            .Where(s => s.ServiceId == serviceId && ((!s.IsBooked && s.Date >= now) || (includeSlotId.HasValue && s.Id == includeSlotId.Value)))
            .OrderBy(s => s.Date)
            .Select(s => new
            {
                s.Id,
                label = s.Date.ToString("dd.MM.yyyy HH:mm")
            })
            .ToListAsync();

        return Json(slots);
    }

    [HttpGet]
    public async Task<IActionResult> Create(int? serviceId)
    {
        var services = await _context.Services.OrderBy(s => s.Name).ToListAsync();
        if (!services.Any())
        {
            TempData["Error"] = "Brak dostêpnych us³ug.";
            return RedirectToAction("Index", "Services");
        }

        var selectedServiceId = serviceId.HasValue && services.Any(s => s.Id == serviceId.Value)
            ? serviceId.Value
            : services.First().Id;

        ViewBag.Services = new SelectList(services, "Id", "Name", selectedServiceId);
        ViewBag.SelectedServiceId = selectedServiceId;
        return View();
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(int serviceId, int slotId)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var slot = await _context.AvailableSlots
            .Include(s => s.Service)
            .FirstOrDefaultAsync(s => s.Id == slotId && s.ServiceId == serviceId);

        if (slot is null || slot.IsBooked || slot.Date < DateTime.Now)
        {
            ModelState.AddModelError(string.Empty, "Wybrany termin jest ju¿ niedostêpny.");
        }

        if (!ModelState.IsValid)
        {
            var services = await _context.Services.OrderBy(s => s.Name).ToListAsync();
            ViewBag.Services = new SelectList(services, "Id", "Name", serviceId);
            ViewBag.SelectedServiceId = serviceId;
            return View();
        }

        slot!.IsBooked = true;

        var reservation = new Reservation
        {
            UserId = userId,
            ServiceId = serviceId,
            Date = slot.Date,
            Status = "Pending"
        };

        _context.Reservations.Add(reservation);
        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["Success"] = "Rezerwacja zosta³a utworzona i oczekuje na potwierdzenie.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id)
    {
        var reservation = await _context.Reservations
            .Include(r => r.Service)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (reservation is null)
            return NotFound();

        if (!CanManageReservation(reservation))
            return Forbid();

        if (reservation.Status == "Cancelled")
        {
            TempData["Error"] = "Anulowanej rezerwacji nie mo¿na edytowaæ.";
            return RedirectToAction(nameof(Index));
        }

        var currentSlot = await _context.AvailableSlots
            .FirstOrDefaultAsync(s => s.ServiceId == reservation.ServiceId && s.Date == reservation.Date);

        var slots = await _context.AvailableSlots
            .Where(s => s.ServiceId == reservation.ServiceId && ((!s.IsBooked && s.Date >= DateTime.Now) || (currentSlot != null && s.Id == currentSlot.Id)))
            .OrderBy(s => s.Date)
            .ToListAsync();

        ViewBag.Slots = new SelectList(
            slots.Select(s => new { s.Id, Label = s.Date.ToString("dd.MM.yyyy HH:mm") }),
            "Id",
            "Label",
            currentSlot?.Id
        );

        return View(reservation);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, int newSlotId)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var reservation = await _context.Reservations
            .Include(r => r.Service)
            .FirstOrDefaultAsync(r => r.Id == id);

        if (reservation is null)
            return NotFound();

        if (!CanManageReservation(reservation))
            return Forbid();

        if (reservation.Status == "Cancelled")
        {
            TempData["Error"] = "Anulowanej rezerwacji nie mo¿na edytowaæ.";
            return RedirectToAction(nameof(Index));
        }

        var newSlot = await _context.AvailableSlots
            .FirstOrDefaultAsync(s => s.Id == newSlotId && s.ServiceId == reservation.ServiceId);

        var oldSlot = await _context.AvailableSlots
            .FirstOrDefaultAsync(s => s.ServiceId == reservation.ServiceId && s.Date == reservation.Date);

        if (newSlot is null || (newSlot.IsBooked && oldSlot?.Id != newSlot.Id))
        {
            TempData["Error"] = "Wybrany termin nie jest ju¿ dostêpny.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        if (oldSlot is not null && oldSlot.Id != newSlot.Id)
            oldSlot.IsBooked = false;

        newSlot.IsBooked = true;
        reservation.Date = newSlot.Date;
        reservation.Status = "Pending";

        await _context.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["Success"] = "Termin rezerwacji zosta³ zaktualizowany.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id)
    {
        await using var transaction = await _context.Database.BeginTransactionAsync();

        var reservation = await _context.Reservations.FirstOrDefaultAsync(r => r.Id == id);
        if (reservation is null)
            return NotFound();

        if (!CanManageReservation(reservation))
            return Forbid();

        if (reservation.Status != "Cancelled")
        {
            var slot = await _context.AvailableSlots
                .FirstOrDefaultAsync(s => s.ServiceId == reservation.ServiceId && s.Date == reservation.Date);

            if (slot is not null)
                slot.IsBooked = false;

            reservation.Status = "Cancelled";
            await _context.SaveChangesAsync();
        }

        await transaction.CommitAsync();

        TempData["Success"] = "Rezerwacja zosta³a anulowana.";
        return RedirectToAction(nameof(Index));
    }

    private bool CanManageReservation(Reservation reservation)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return reservation.UserId == userId || User.IsInRole("Admin");
    }
}
