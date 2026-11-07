using System.Data;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;

namespace SportCourt.Web.Services.Payments;

public enum RemainingPaymentStatus
{
    Recorded,
    BookingNotFound,
    BookingNotConfirmed,
    AlreadyPaid,
    InvalidMethod,
    InvalidAmount
}

public sealed record RemainingPaymentResult(RemainingPaymentStatus Status, decimal RemainingAmount);

public static class RemainingPaymentService
{
    public static async Task<RemainingPaymentResult> RecordAsync(
        SportCourtDbContext db,
        int bookingId,
        decimal amount,
        string method,
        DateTimeOffset paidAt,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);

        if (method is not ("cash" or "transfer"))
        {
            return new(RemainingPaymentStatus.InvalidMethod, 0m);
        }

        if (amount <= 0m || decimal.Truncate(amount) != amount)
        {
            return new(RemainingPaymentStatus.InvalidAmount, 0m);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);

        var booking = await db.Bookings.SingleOrDefaultAsync(x => x.Id == bookingId, cancellationToken);
        if (booking is null)
        {
            return new(RemainingPaymentStatus.BookingNotFound, 0m);
        }

        if (booking.Status != "confirmed")
        {
            return new(RemainingPaymentStatus.BookingNotConfirmed, 0m);
        }

        var paid = await db.Payments.Where(x => x.BookingId == bookingId)
            .SumAsync(x => (decimal?)x.Amount, cancellationToken) ?? 0m;
        var remaining = PaymentRules.CalculateRemaining(booking.TotalAmount, paid);

        if (remaining == 0m)
        {
            return new(RemainingPaymentStatus.AlreadyPaid, 0m);
        }

        if (amount > remaining)
        {
            return new(RemainingPaymentStatus.InvalidAmount, remaining);
        }

        db.Payments.Add(new Payment
        {
            BookingId = bookingId,
            Amount = amount,
            Method = method,
            PaidAt = paidAt
        });

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new(RemainingPaymentStatus.Recorded, 0m);
    }
}
