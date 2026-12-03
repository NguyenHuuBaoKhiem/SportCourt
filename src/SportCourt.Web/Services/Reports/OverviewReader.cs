using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.ViewModels;
using SportCourt.Web.Services.Payments;

namespace SportCourt.Web.Services.Reports;

public static class OverviewReader
{
    public static async Task<AdminOverviewViewModel> ReadAsync(SportCourtDbContext db, int days = 7,
        CancellationToken ct = default, DateTimeOffset? asOf = null)
    {
        days = days == 14 ? 14 : 7;
        var now = asOf ?? DateTimeOffset.UtcNow;
        var today = ReportDates.VietnamDate(now); var first = today.AddDays(1 - days);
        var (todayStart, tomorrow) = ReportDates.Bounds(today, today);
        var cash = await AnalyticsReader.ReadAsync(db, new(first, today), ct, now);
        var (rangeStart, _) = ReportDates.Bounds(first, today);
        var daily = await db.Bookings.AsNoTracking().Where(b => b.CreatedAt >= rangeStart && b.CreatedAt < tomorrow)
            .GroupBy(b => new { Day = EF.Functions.AtTimeZone(b.CreatedAt, "SE Asia Standard Time").Date, b.Status })
            .Select(g => new { g.Key.Day, g.Key.Status, Count = g.Count() }).ToListAsync(ct);
        var activity = Enumerable.Range(0, days).Select(i =>
        {
            var date = first.AddDays(i); var rows = daily.Where(d => DateOnly.FromDateTime(d.Day) == date).ToList();
            return new AdminBookingDay(date, rows.Where(d => d.Status is "confirmed" or "completed").Sum(d => d.Count),
                rows.Where(d => d.Status == "pending").Sum(d => d.Count), rows.Where(d => d.Status == "cancelled").Sum(d => d.Count));
        }).ToList();
        var cutoff = now - PaymentRules.BookingHoldDuration;
        var pending = db.Bookings.AsNoTracking().Where(b => b.Status == "pending");
        var stale = BookingAttention.Filter(db, db.Bookings.AsNoTracking(), "expired-pending", now);
        var waiting = await pending.CountAsync(b => b.CreatedAt > cutoff, ct);
        var active = await db.Courts.CountAsync(c => c.Status == "active", ct);
        var summaries = from b in db.Bookings.AsNoTracking()
            join c in db.Courts.AsNoTracking() on b.CourtId equals c.Id
            join s in db.Sports on c.SportId equals s.Id
            join customer in db.Customers.AsNoTracking() on b.CustomerId equals customer.Id
            select new BookingSummaryViewModel { Id = b.Id, BookingCode = b.BookingCode,
                CourtName = s.Name + (c.FootballTeamSize.HasValue ? " " + c.FootballTeamSize + " người" : "") + " - Sân số " + c.CourtNumber,
                CustomerName = customer.FullName, Phone = customer.Phone, StartsAt = b.StartsAt, EndsAt = b.EndsAt,
                CreatedAt = b.CreatedAt, TotalAmount = b.TotalAmount, Status = b.Status,
                PaidAmount = db.Payments.Where(p => p.BookingId == b.Id).Sum(p => (decimal?)p.Amount) ?? 0m };
        var todayRows = summaries.Where(b => b.StartsAt >= todayStart && b.StartsAt < tomorrow &&
            (b.Status == "confirmed" || b.Status == "completed" || (b.Status == "pending" && b.CreatedAt > cutoff)));
        var scheduleCount = await todayRows.CountAsync(ct);
        var todayConfirmed = todayRows.Where(b => b.Status == "confirmed" || b.Status == "completed");
        var playingCount = await todayConfirmed.CountAsync(ct);
        var minutes = await todayConfirmed.SumAsync(b => (int?)EF.Functions.DateDiffMinute(b.StartsAt, b.EndsAt), ct) ?? 0;
        // Sort current/upcoming play before earlier sessions, always with a deterministic tie-breaker.
        var schedule = await todayRows.OrderBy(b => b.EndsAt <= now).ThenBy(b => b.StartsAt).ThenBy(b => b.Id).Take(8).ToListAsync(ct);
        var recent = await summaries.OrderByDescending(b => b.CreatedAt).ThenByDescending(b => b.Id).Take(6).ToListAsync(ct);
        var unpaid = await BookingAttention.Filter(db, db.Bookings.AsNoTracking(), "ended-unpaid", now).CountAsync(ct);
        var incomplete = await BookingAttention.Filter(db, db.Bookings.AsNoTracking(), "ended-paid", now).CountAsync(ct);
        var cancelledIds = BookingAttention.Filter(db, db.Bookings.AsNoTracking(), "cancelled-paid", now).Select(b => b.Id);
        var cancelledBalances = await summaries.Where(b => cancelledIds.Contains(b.Id)).Select(b => b.PaidAmount).ToListAsync(ct);
        var cancelledCount = cancelledBalances.Count;
        var cancelledAmount = cancelledBalances.Sum();
        return new(today, days, activity.Last().Total, active, waiting,
            cash.Periods.Single(p => p.Date == today).Amount, activity, recent)
        {
            UpdatedAt = now, CashTrend = cash, TodayPlayingBookings = playingCount, TodayScheduleCount = scheduleCount,
            TodayBookedHours = minutes / 60m, TodaySchedule = schedule, UnpaidEndedBookings = unpaid,
            UncompletedBookings = incomplete, CancelledPaidBookings = cancelledCount, CancelledReceived = cancelledAmount,
            ExpiredPending = await stale.CountAsync(ct)
        };
    }
}
