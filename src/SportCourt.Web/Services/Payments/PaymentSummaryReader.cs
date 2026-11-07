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
    {
        ArgumentNullException.ThrowIfNull(db);

        var booking = await db.Bookings.AsNoTracking()
            .Where(x => x.Id == bookingId)
            .Select(x => new { x.Id, x.BookingCode, x.Status, x.TotalAmount, x.CreatedAt })
            .SingleOrDefaultAsync(cancellationToken);

        if (booking is null)
        {
            return null;
        }

        var paidAmount = await db.Payments.AsNoTracking()
            .Where(x => x.BookingId == bookingId)
            .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;

        var holdExpiresAt = booking.CreatedAt.Add(PaymentRules.BookingHoldDuration);
        var hasActiveAttempt = await db.VnpayPaymentAttempts.AsNoTracking()
            .AnyAsync(x => x.BookingId == bookingId && x.Status == "pending" && x.ExpiresAt > now,
                cancellationToken);

        return new PaymentSummary(
            booking.Id,
            booking.BookingCode,
            booking.Status,
            booking.TotalAmount,
            paidAmount,
            PaymentRules.CalculateDeposit(booking.TotalAmount),
            PaymentRules.CalculateRemaining(booking.TotalAmount, paidAmount),
            holdExpiresAt,
            booking.Status == "pending" && now < holdExpiresAt && booking.TotalAmount > 0m &&
                decimal.Truncate(booking.TotalAmount) == booking.TotalAmount &&
                paidAmount == 0m && !hasActiveAttempt);
    }
}
