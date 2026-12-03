using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.Services;
using SportCourt.Web.Services.Reports;

namespace SportCourt.Web.Controllers;

[Authorize]
public class AdminBookingsController(SportCourtDbContext db) : Controller
{
    private readonly BookingService service = new(db);

    [HttpGet]
    public async Task<IActionResult> Index(DateOnly? date, int? courtId, string? status,
        bool unpaid, DateOnly? created, string? q, CancellationToken ct, string? attention = null)
    {
        // An attention drill-down is a read-only snapshot. Normal booking management keeps its existing expiry behavior.
        if (BookingAttention.Label(attention) is null) await service.ExpirePendingAsync(null, ct);
        var query = BookingAttention.Filter(db, db.Bookings.AsNoTracking(), attention, DateTimeOffset.UtcNow);
        if (date.HasValue)
        {
            var start = BookingService.AtVietnamTime(date.Value, 0);
            var end = start.AddDays(1);
            query = query.Where(b => b.StartsAt >= start && b.StartsAt < end);
        }
        if (courtId.HasValue) query = query.Where(b => b.CourtId == courtId.Value);
        if (status is "pending" or "confirmed" or "completed" or "cancelled") query = query.Where(b => b.Status == status);
        if (created.HasValue)
        {
            var createdStart = BookingService.AtVietnamTime(created.Value, 0);
            var createdEnd = createdStart.AddDays(1);
            query = query.Where(b => b.CreatedAt >= createdStart && b.CreatedAt < createdEnd);
        }
        if (unpaid)
            query = query.Where(b => b.Status == "confirmed" &&
                (db.Payments.Where(p => p.BookingId == b.Id).Sum(p => (decimal?)p.Amount) ?? 0m) < b.TotalAmount);
        var search = q?.Trim();
        if (!string.IsNullOrWhiteSpace(search))
            query = query.Where(b => b.BookingCode.Contains(search) ||
                db.Customers.Any(c => c.Id == b.CustomerId &&
                    (c.FullName.Contains(search) || c.Phone.Contains(search))));
        var rows = await (from b in query
            join c in db.Courts.AsNoTracking() on b.CourtId equals c.Id
            join s in db.Sports on c.SportId equals s.Id
            join customer in db.Customers.AsNoTracking() on b.CustomerId equals customer.Id
            orderby b.CreatedAt descending, b.Id descending
            select new BookingSummaryViewModel { Id = b.Id, BookingCode = b.BookingCode,
                CourtName = s.Name + (c.FootballTeamSize.HasValue ? " " + c.FootballTeamSize + " người" : "") + " - Sân số " + c.CourtNumber,
                CustomerName = customer.FullName, Phone = customer.Phone, StartsAt = b.StartsAt, EndsAt = b.EndsAt,
                CreatedAt = b.CreatedAt, TotalAmount = b.TotalAmount, Status = b.Status,
                PaidAmount = db.Payments.Where(p => p.BookingId == b.Id).Sum(p => (decimal?)p.Amount) ?? 0m })
            .Take(100).ToListAsync(ct);
        var model = new AdminBookingsIndexViewModel { Date = date, CourtId = courtId, Status = status,
            Courts = await (from court in db.Courts.AsNoTracking()
                join sport in db.Sports on court.SportId equals sport.Id
                orderby sport.Id, court.CourtNumber
                select new Court { Id = court.Id, Name = sport.Name + (court.FootballTeamSize.HasValue ? " " + court.FootballTeamSize + " người" : "") + " - Sân số " + court.CourtNumber })
                .ToListAsync(ct) };
        model.Bookings.AddRange(rows);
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
