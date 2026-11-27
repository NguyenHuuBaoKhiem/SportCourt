using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;

namespace SportCourt.Web.Services.Payments;

public sealed record PaymentSummary(
    int BookingId,
    string BookingCode,
    string BookingStatus,
    decimal TotalAmount,
    decimal PaidAmount,
    decimal DepositAmount,
    decimal RemainingAmount,
    DateTimeOffset HoldExpiresAt,
    bool CanStartDeposit);

public static class PaymentSummaryReader
{
    public static async Task<PaymentSummary?> GetAsync(
        SportCourtDbContext db,
        int bookingId,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
        => (await GetManyAsync(db, [bookingId], now, cancellationToken)).SingleOrDefault();

    public static async Task<IReadOnlyList<PaymentSummary>> GetManyAsync(
        SportCourtDbContext db,
        IReadOnlyCollection<int> bookingIds,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        if (bookingIds.Count == 0) return [];

        var bookings = await db.Bookings.AsNoTracking()
            .Where(booking => bookingIds.Contains(booking.Id))
            .Select(booking => new
            {
                booking.Id,
                booking.BookingCode,
                booking.Status,
                booking.TotalAmount,
                booking.CreatedAt,
                PaidAmount = db.Payments.Where(payment => payment.BookingId == booking.Id)
                    .Sum(payment => (decimal?)payment.Amount) ?? 0m,
                HasActiveAttempt = db.VnpayPaymentAttempts.Any(attempt => attempt.BookingId == booking.Id &&
                    attempt.Status == "pending" && attempt.ExpiresAt > now)
            }).ToListAsync(cancellationToken);

        return bookings.Select(booking =>
        {
            var holdExpiresAt = booking.CreatedAt.Add(PaymentRules.CustomerPaymentDuration);
            return new PaymentSummary(
                booking.Id,
                booking.BookingCode,
                booking.Status,
                booking.TotalAmount,
                booking.PaidAmount,
                PaymentRules.CalculateDeposit(booking.TotalAmount),
                PaymentRules.CalculateRemaining(booking.TotalAmount, booking.PaidAmount),
                holdExpiresAt,
                booking.Status == "pending" && now < holdExpiresAt && booking.TotalAmount > 0m &&
                    decimal.Truncate(booking.TotalAmount) == booking.TotalAmount &&
                    booking.PaidAmount == 0m && !booking.HasActiveAttempt);
        }).ToList();
    }
}
