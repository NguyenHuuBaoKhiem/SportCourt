using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.Models.Reports;
using SportCourt.Web.Services.Payments;

namespace SportCourt.Web.Services.Reports;

public static class AnalyticsReader
{
    public static IQueryable<Booking> Bookings(SportCourtDbContext db, int? sportId, int? courtId) =>
        db.Bookings.AsNoTracking().Where(b => (!courtId.HasValue || b.CourtId == courtId) &&
            (!sportId.HasValue || db.Courts.Any(c => c.Id == b.CourtId && c.SportId == sportId)));

    public static async Task<AnalyticsReport> ReadAsync(SportCourtDbContext db, ReportScope scope,
        CancellationToken ct = default, DateTimeOffset? asOf = null)
    {
        var (start, end) = ReportDates.Bounds(scope.From, scope.To);
        if (scope.Group is not ("day" or "month")) throw new ArgumentException("Unsupported report grouping.", nameof(scope));
        if (scope.SportId is <= 0 || scope.CourtId is <= 0) throw new ArgumentOutOfRangeException(nameof(scope), "Identifiers must be positive.");
        var now = asOf ?? DateTimeOffset.UtcNow;
        var cutoff = now - PaymentRules.BookingHoldDuration;
        var bookings = Bookings(db, scope.SportId, scope.CourtId);
        // A compact projection per booking, rather than a query per row or a join that duplicates payments.
        var cohort = await bookings.Where(b => b.CreatedAt >= start && b.CreatedAt < end)
            .Select(b => new { b.Id, b.CourtId, b.Status, b.TotalAmount, b.CreatedAt,
                Paid = db.Payments.Where(p => p.BookingId == b.Id).Sum(p => (decimal?)p.Amount) ?? 0m,
                HasDeposit = db.Payments.Any(p => p.BookingId == b.Id && p.Method == "vnpay") })
            .ToListAsync(ct);
        // Convert each stored offset to Vietnam time before SQL date grouping.
        var cash = await (from p in db.Payments.AsNoTracking()
            join b in bookings on p.BookingId equals b.Id
            where p.PaidAt >= start && p.PaidAt < end
            group p by new { BookingId = b.Id, Day = EF.Functions.AtTimeZone(p.PaidAt, "SE Asia Standard Time").Date, b.CourtId, p.Method, Cancelled = b.Status == "cancelled" } into g
            select new { g.Key.BookingId, g.Key.Day, g.Key.CourtId, g.Key.Method, g.Key.Cancelled, Amount = g.Sum(p => p.Amount), Count = g.Count() }).ToListAsync(ct);
        var played = await bookings.Where(b => b.StartsAt >= start && b.StartsAt < end && (b.Status == "confirmed" || b.Status == "completed"))
            .GroupBy(b => b.CourtId).Select(g => new { CourtId = g.Key, Count = g.Count(),
                Minutes = g.Sum(b => EF.Functions.DateDiffMinute(b.StartsAt, b.EndsAt)) }).ToListAsync(ct);
        var courts = await (from c in db.Courts.AsNoTracking() join s in db.Sports on c.SportId equals s.Id
            where (!scope.SportId.HasValue || c.SportId == scope.SportId) && (!scope.CourtId.HasValue || c.Id == scope.CourtId)
            orderby s.Name, c.FootballTeamSize, c.CourtNumber, c.Id
            select new { c.Id, Sport = s.Name, Name = s.Name + (c.FootballTeamSize.HasValue ? " " + c.FootballTeamSize + " người" : "") + " - Sân số " + c.CourtNumber }).ToListAsync(ct);
        var vnpay = cash.Where(p => p.Method == "vnpay").Sum(p => p.Amount);
        var received = cash.Sum(p => p.Amount);
        var totals = new PaymentReportTotals(cohort.Count(b => b.Status == "pending"), cohort.Count(b => b.Status == "confirmed"),
            cohort.Count(b => b.Status == "completed"), cohort.Count(b => b.Status == "cancelled"), received, vnpay,
            cash.Where(p => p.Method == "vnpay" && p.Cancelled).Sum(p => p.Amount), received - vnpay,
            cohort.Where(b => b.Status is "confirmed" or "completed").Sum(b => Math.Max(0m, b.TotalAmount - b.Paid)));
        DateOnly Bucket(DateOnly date) => scope.Group == "month" ? new(date.Year, date.Month, 1) : date;
        var grouped = cash.GroupBy(p => Bucket(DateOnly.FromDateTime(p.Day))).ToDictionary(g => g.Key,
            g => new CashPeriod(g.Key, g.Sum(p => p.Amount), g.Where(p => p.Cancelled).Sum(p => p.Amount), g.Sum(p => p.Count)));
        var dates = Enumerable.Range(0, scope.To.DayNumber - scope.From.DayNumber + 1).Select(i => Bucket(scope.From.AddDays(i))).Distinct();
        // Derive the count from the same result as its amount; another query could observe a
        // status change or new payment between the warning count and cash total.
        var cancelledPaid = cash.Where(p => p.Cancelled).Select(p => p.BookingId).Distinct().Count();
        return new(scope, now, totals, dates.Select(d => grouped.GetValueOrDefault(d) ?? new CashPeriod(d, 0m, 0m, 0)).ToList(),
            cash.GroupBy(p => p.Method).Select(g => new PaymentMethodTotal(g.Key, g.Sum(p => p.Amount), g.Sum(p => p.Count)))
                .OrderByDescending(p => p.Amount).ThenBy(p => p.Method).ToList(),
            courts.Select(c => new CourtReportRow(c.Id, c.Name, c.Sport, cohort.Count(b => b.CourtId == c.Id),
                cash.Where(p => p.CourtId == c.Id).Sum(p => p.Amount), played.FirstOrDefault(p => p.CourtId == c.Id)?.Count ?? 0,
                (played.FirstOrDefault(p => p.CourtId == c.Id)?.Minutes ?? 0) / 60m)).ToList(),
            cash.Sum(p => p.Count), cancelledPaid, cohort.Count(b => b.Status == "pending" && b.CreatedAt <= cutoff && !b.HasDeposit));
    }
}
