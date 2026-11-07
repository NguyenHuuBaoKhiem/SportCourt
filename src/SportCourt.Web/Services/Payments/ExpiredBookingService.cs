using System.Data;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;

namespace SportCourt.Web.Services.Payments;

public sealed class ExpiredBookingService(IServiceScopeFactory scopes,
    ILogger<ExpiredBookingService> logger) : BackgroundService
{
    private static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(30);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await ExpireAsync(DateTimeOffset.UtcNow, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception error)
            {
                logger.LogError(error, "Could not expire pending SportCourt bookings");
            }

            try
            {
                await Task.Delay(ScanInterval, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
        }
    }

    internal async Task<int> ExpireAsync(DateTimeOffset now, CancellationToken cancellationToken)
    {
        var total = 0;
        var cutoff = now.Subtract(PaymentRules.BookingHoldDuration);

        while (true)
        {
            await using var scope = scopes.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<SportCourtDbContext>();
            await using var transaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken);

            var bookings = await db.Bookings
                .Where(booking => booking.Status == "pending" && booking.CreatedAt <= cutoff &&
                    !db.Payments.Any(payment => payment.BookingId == booking.Id))
                .OrderBy(booking => booking.Id)
                .Take(100)
                .ToListAsync(cancellationToken);

            if (bookings.Count == 0)
            {
                await transaction.CommitAsync(cancellationToken);
                break;
            }

            var bookingIds = bookings.Select(booking => booking.Id).ToArray();
            var attempts = await db.VnpayPaymentAttempts
                .Where(attempt => bookingIds.Contains(attempt.BookingId) &&
                    attempt.Status == "pending" && attempt.ExpiresAt <= now)
                .ToListAsync(cancellationToken);

            foreach (var booking in bookings) booking.Status = "cancelled";
            foreach (var attempt in attempts)
            {
                attempt.Status = "expired";
                attempt.CompletedAt = now;
            }

            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            total += bookings.Count;

            if (bookings.Count < 100) break;
        }

        if (total > 0) logger.LogInformation("Expired {Count} pending SportCourt bookings", total);
        return total;
    }
}
