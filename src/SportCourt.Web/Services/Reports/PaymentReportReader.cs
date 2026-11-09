using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models.Reports;

namespace SportCourt.Web.Services.Reports;

public static class PaymentReportReader
{
    public static async Task<PaymentReportTotals> ReadAsync(SportCourtDbContext db,
        DateOnly from, DateOnly to, CancellationToken cancellationToken = default)
    {
        if (from > to || to.DayNumber - from.DayNumber > 366)
            throw new ArgumentOutOfRangeException(nameof(to), "Date range must be at most 366 days.");

        var start = new DateTimeOffset(from.ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7));
        var end = new DateTimeOffset(to.AddDays(1).ToDateTime(TimeOnly.MinValue), TimeSpan.FromHours(7));

        var bookings = await db.Bookings.AsNoTracking()
            .Where(booking => booking.CreatedAt >= start && booking.CreatedAt < end)
            .Select(booking => new
            {
                booking.Status,
                booking.TotalAmount,
                PaidAmount = db.Payments.Where(payment => payment.BookingId == booking.Id)
                    .Sum(payment => (decimal?)payment.Amount) ?? 0m
            })
            .ToListAsync(cancellationToken);

        var payments = await (from payment in db.Payments.AsNoTracking()
                join booking in db.Bookings.AsNoTracking() on payment.BookingId equals booking.Id
                where payment.PaidAt >= start && payment.PaidAt < end
                group payment by new { payment.Method, booking.Status } into grouped
                select new
                {
                    grouped.Key.Method,
                    BookingStatus = grouped.Key.Status,
                    Amount = grouped.Sum(payment => payment.Amount)
                })
            .ToListAsync(cancellationToken);

        var received = payments.Sum(payment => payment.Amount);
        var vnpay = payments.Where(payment => payment.Method == "vnpay")
            .Sum(payment => payment.Amount);
        var cancelledVnpay = payments.Where(payment => payment.Method == "vnpay" &&
            payment.BookingStatus == "cancelled").Sum(payment => payment.Amount);
        var remaining = bookings.Where(booking => booking.Status is "confirmed" or "completed")
            .Sum(booking => Math.Max(0m, booking.TotalAmount - booking.PaidAmount));

        return new PaymentReportTotals(
            bookings.Count(booking => booking.Status == "pending"),
            bookings.Count(booking => booking.Status == "confirmed"),
            bookings.Count(booking => booking.Status == "completed"),
            bookings.Count(booking => booking.Status == "cancelled"),
            received,
            vnpay,
            cancelledVnpay,
            received - vnpay,
            remaining);
    }
}
