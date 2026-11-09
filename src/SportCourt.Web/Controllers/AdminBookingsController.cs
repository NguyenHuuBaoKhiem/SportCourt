using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.Services;

namespace SportCourt.Web.Controllers;

[Authorize]
public class AdminBookingsController(SportCourtDbContext db) : Controller
{
    private readonly BookingService service = new(db);

    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? date, int? courtId, string? status, CancellationToken ct)
    {
        await service.ExpirePendingAsync(null, ct);
        var query = db.Bookings.AsNoTracking().AsQueryable();
        if (date.HasValue)
        {
            var start = BookingService.AtVietnamTime(date.Value, 0);
            var end = start.AddDays(1);
            query = query.Where(b => b.StartsAt >= start && b.StartsAt < end);
        }
        if (courtId.HasValue) query = query.Where(b => b.CourtId == courtId.Value);
        if (status is "pending" or "confirmed" or "completed" or "cancelled") query = query.Where(b => b.Status == status);
        var ids = await query.OrderByDescending(b => b.CreatedAt).Select(b => b.Id).Take(100).ToListAsync(ct);
        var model = new AdminBookingsIndexViewModel { Date = date, CourtId = courtId, Status = status,
            Courts = await db.Courts.AsNoTracking().OrderBy(c => c.Name).ToListAsync(ct) };
        foreach (var id in ids)
        {
            var summary = await service.GetSummaryAsync(id, ct);
            if (summary is not null) model.Bookings.Add(summary);
        }
        return View(model);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id, CancellationToken ct)
    {
        await service.ExpirePendingAsync(null, ct);
        var model = await service.GetSummaryAsync(id, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancel(int id, CancellationToken ct)
    {
        TempData["BookingMessage"] = await service.ChangeStatusAsync(id, "cancel", ct);
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Complete(int id, CancellationToken ct)
    {
        TempData["BookingMessage"] = await service.ChangeStatusAsync(id, "complete", ct);
        return RedirectToAction(nameof(Details), new { id });
    }
}
