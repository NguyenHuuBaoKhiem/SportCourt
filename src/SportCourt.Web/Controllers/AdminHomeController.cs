using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.Services;
using SportCourt.Web.ViewModels;

namespace SportCourt.Web.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminHomeController(SportCourtDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int days = 7, CancellationToken cancellationToken = default)
    {
        days = days == 14 ? 14 : 7;
        var today = DateOnly.FromDateTime(BookingService.VietnamNow.DateTime);
        var firstDay = today.AddDays(1 - days);
        var todayStart = BookingService.AtVietnamTime(today, 0);
        var tomorrow = todayStart.AddDays(1);
        var rangeStart = BookingService.AtVietnamTime(firstDay, 0);

        var bookings = db.Bookings.AsNoTracking();
        var activity = await bookings
            .Where(booking => booking.CreatedAt >= rangeStart && booking.CreatedAt < tomorrow)
            .Select(booking => new { booking.CreatedAt, booking.Status })
            .ToListAsync(cancellationToken);
        var byDay = activity.ToLookup(booking =>
            DateOnly.FromDateTime(booking.CreatedAt.ToOffset(TimeSpan.FromHours(7)).DateTime));
        var daily = Enumerable.Range(0, days).Select(index =>
        {
            var date = firstDay.AddDays(index);
            var rows = byDay[date];
            return new AdminBookingDay(date,
                rows.Count(booking => booking.Status is "confirmed" or "completed"),
                rows.Count(booking => booking.Status == "pending"),
                rows.Count(booking => booking.Status == "cancelled"));
        }).ToList();

        var activeCourts = await db.Courts.CountAsync(court => court.Status == "active", cancellationToken);
        var pending = await bookings.CountAsync(booking => booking.Status == "pending", cancellationToken);
        var revenue = await db.Payments
            .Where(payment => payment.PaidAt >= todayStart && payment.PaidAt < tomorrow)
            .SumAsync(payment => (decimal?)payment.Amount, cancellationToken) ?? 0;
        var recent = await (from booking in bookings
            join court in db.Courts.AsNoTracking() on booking.CourtId equals court.Id
            join sport in db.Sports on court.SportId equals sport.Id
            join customer in db.Customers.AsNoTracking() on booking.CustomerId equals customer.Id
            orderby booking.CreatedAt descending, booking.Id descending
            select new BookingSummaryViewModel
            {
                Id = booking.Id,
                BookingCode = booking.BookingCode,
                CourtName = sport.Name + (court.FootballTeamSize.HasValue ? " " + court.FootballTeamSize + " người" : "") + " - Sân số " + court.CourtNumber,
                CustomerName = customer.FullName,
                StartsAt = booking.StartsAt,
                TotalAmount = booking.TotalAmount,
                PaidAmount = db.Payments.Where(payment => payment.BookingId == booking.Id)
                    .Sum(payment => (decimal?)payment.Amount) ?? 0,
                Status = booking.Status
            }).Take(6).ToListAsync(cancellationToken);

        return View(new AdminOverviewViewModel(today, days, byDay[today].Count(),
            activeCourts, pending, revenue, daily, recent));
    }
}
