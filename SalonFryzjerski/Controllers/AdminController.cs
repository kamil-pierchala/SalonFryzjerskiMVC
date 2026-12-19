using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SalonFryzjerski.Data;
using SalonFryzjerski.Models;

namespace SalonFryzjerski.Controllers;

[Authorize(Roles = "Admin")]
public class AdminController : Controller
{
    private readonly ApplicationDbContext _context;

    public AdminController(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<IActionResult> Index()
    {
        var reservations = await _context.Reservations
            .Include(r => r.Service)
            .Include(r => r.User)
            .OrderByDescending(r => r.Date)
            .ToListAsync();

        var services = await _context.Services
            .Include(s => s.Reservations)
            .OrderBy(s => s.Name)
            .ToListAsync();

        ViewBag.Services = services;
        ViewBag.ServiceSelect = new SelectList(services, "Id", "Name");

        ViewBag.TotalCount = reservations.Count;
        ViewBag.PendingCount = reservations.Count(r => r.Status == "Pending");
        ViewBag.ApprovedCount = reservations.Count(r => r.Status == "Approved");
        ViewBag.CancelledCount = reservations.Count(r => r.Status == "Cancelled");
        ViewBag.EstimatedRevenue = reservations
            .Where(r => r.Status == "Approved")
            .Sum(r => r.Service.Price);

        return View(reservations);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SetStatus(int id, string status)
    {
        var allowedStatuses = new[] { "Pending", "Approved", "Cancelled" };
        if (!allowedStatuses.Contains(status))
        {
            TempData["Error"] = "Nieprawid³owy status rezerwacji.";
            return RedirectToAction(nameof(Index));
        }

        var reservation = await _context.Reservations.FirstOrDefaultAsync(r => r.Id == id);
        if (reservation is null)
            return NotFound();

        if (status != "Cancelled")
        {
            var conflict = await _context.Reservations.AnyAsync(r =>
                r.Id != reservation.Id &&
                r.Status != "Cancelled" &&
                r.Date == reservation.Date);

            if (conflict)
            {
                TempData["Error"] = "Na ten termin istnieje ju¿ inna aktywna rezerwacja.";
                return RedirectToAction(nameof(Index));
            }
        }

        reservation.Status = status;
        await _context.SaveChangesAsync();

        TempData["Success"] = "Status rezerwacji zosta³ zaktualizowany.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreateService(string name, string description, decimal price)
    {
        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(description) || price <= 0)
        {
            TempData["Error"] = "Uzupe³nij poprawnie nazwê, opis oraz cenê us³ugi.";
            return RedirectToAction(nameof(Index));
        }

        _context.Services.Add(new Service
        {
            Name = name.Trim(),
            Description = description.Trim(),
            Price = price
        });
        await _context.SaveChangesAsync();

        TempData["Success"] = "Dodano now¹ us³ugê.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditService(int id, string name, string description, decimal price)
    {
        var service = await _context.Services.FindAsync(id);
        if (service is null)
            return NotFound();

        if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(description) || price <= 0)
        {
            TempData["Error"] = "Nieprawid³owe dane us³ugi.";
            return RedirectToAction(nameof(Index));
        }

        service.Name = name.Trim();
        service.Description = description.Trim();
        service.Price = price;

        await _context.SaveChangesAsync();

        TempData["Success"] = "Zaktualizowano us³ugê.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteService(int id)
    {
        var service = await _context.Services
            .Include(s => s.Reservations)
            .FirstOrDefaultAsync(s => s.Id == id);

        if (service is null)
            return NotFound();

        if (service.Reservations.Any())
        {
            TempData["Error"] = "Nie mo¿na usun¹æ us³ugi, która ma powi¹zane rezerwacje.";
            return RedirectToAction(nameof(Index));
        }

        var slots = await _context.AvailableSlots.Where(s => s.ServiceId == id).ToListAsync();
        if (slots.Count > 0)
            _context.AvailableSlots.RemoveRange(slots);

        _context.Services.Remove(service);
        await _context.SaveChangesAsync();

        TempData["Success"] = "Usuniêto us³ugê.";
        return RedirectToAction(nameof(Index));
    }
}
