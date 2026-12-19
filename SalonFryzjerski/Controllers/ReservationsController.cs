using System.Globalization;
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
    private const int OpenHour = 9;
    private const int LastSlotHour = 16; // 16:00 -> wizyta do 17:00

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
    public async Task<IActionResult> GetAvailableSlots(int serviceId, string date)
    {
        if (string.IsNullOrWhiteSpace(date) ||
            !DateTime.TryParseExact(date, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate))
        {
            return BadRequest("Nieprawid³owy format daty.");
        }

        var dayStart = parsedDate.Date;
        if (dayStart < DateTime.Today)
            return Json(Array.Empty<object>());

        var dayEnd = dayStart.AddDays(1);
        var now = DateTime.Now;

        var bookedDates = await _context.Reservations
            .Where(r => r.Status != "Cancelled" && r.Date >= dayStart && r.Date < dayEnd)
            .Select(r => r.Date)
            .ToListAsync();

        var bookedSet = bookedDates.ToHashSet();

        var slots = new List<object>();
        for (int hour = OpenHour; hour <= LastSlotHour; hour++)
        {
            var slotDate = dayStart.AddHours(hour);
            if (slotDate <= now)
                continue;

            if (bookedSet.Contains(slotDate))
                continue;

            slots.Add(new
            {
                dateTime = slotDate.ToString("yyyy-MM-ddTHH:mm"),
                time = slotDate.ToString("HH:mm")
            });
        }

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
    public async Task<IActionResult> Create(int serviceId, DateTime selectedDateTime)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId) || !await _context.Users.AnyAsync(u => u.Id == userId))
        {
            return Challenge();
        }

        var serviceExists = await _context.Services.AnyAsync(s => s.Id == serviceId);
        if (!serviceExists)
        {
            ModelState.AddModelError(string.Empty, "Wybrana us³uga nie istnieje.");
        }

        if (selectedDateTime <= DateTime.Now ||
            selectedDateTime.Hour < OpenHour ||
            selectedDateTime.Hour > LastSlotHour ||
            selectedDateTime.Minute != 0)
        {
            ModelState.AddModelError(string.Empty, "Wybrana godzina jest poza godzinami otwarcia salonu (9:00–17:00) lub ju¿ minê³a.");
        }

        await using var transaction = await _context.Database.BeginTransactionAsync();

        var isTaken = await _context.Reservations
            .AnyAsync(r => r.Status != "Cancelled" && r.Date == selectedDateTime);

        if (isTaken)
        {
            ModelState.AddModelError(string.Empty, "Wybrany termin zosta³ ju¿ zarezerwowany.");
        }

        if (!ModelState.IsValid)
        {
            var services = await _context.Services.OrderBy(s => s.Name).ToListAsync();
            ViewBag.Services = new SelectList(services, "Id", "Name", serviceId);
            ViewBag.SelectedServiceId = serviceId;
            return View();
        }

        var reservation = new Reservation
        {
            UserId = userId,
            ServiceId = serviceId,
            Date = selectedDateTime,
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

        return View(reservation);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, DateTime selectedDateTime)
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

        if (selectedDateTime <= DateTime.Now ||
            selectedDateTime.Hour < OpenHour ||
            selectedDateTime.Hour > LastSlotHour ||
            selectedDateTime.Minute != 0)
        {
            TempData["Error"] = "Wybrana godzina jest nieprawid³owa.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        var isTaken = await _context.Reservations
            .AnyAsync(r => r.Id != reservation.Id && r.Status != "Cancelled" && r.Date == selectedDateTime);

        if (isTaken)
        {
            TempData["Error"] = "Wybrany termin jest ju¿ zajêty.";
            return RedirectToAction(nameof(Edit), new { id });
        }

        reservation.Date = selectedDateTime;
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
        var reservation = await _context.Reservations.FirstOrDefaultAsync(r => r.Id == id);
        if (reservation is null)
            return NotFound();

        if (!CanManageReservation(reservation))
            return Forbid();

        if (reservation.Status != "Cancelled")
        {
            reservation.Status = "Cancelled";
            await _context.SaveChangesAsync();
        }

        TempData["Success"] = "Rezerwacja zosta³a anulowana.";
        return RedirectToAction(nameof(Index));
    }

    private bool CanManageReservation(Reservation reservation)
    {
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        return reservation.UserId == userId || User.IsInRole("Admin");
    }
}
