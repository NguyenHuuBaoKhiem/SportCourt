using System.Data.Common;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using SportCourt.Web.Hubs;
using SportCourt.Web.Models;

namespace SportCourt.Web.Services;

// One collector per DbContext scope. Never announce uncommitted or rolled-back changes.
public sealed class CourtScheduleNotifications(IHubContext<CourtScheduleHub> hub,
    ILogger<CourtScheduleNotifications> logger)
{
    private readonly HashSet<int> courts = [];

    public void Capture(DbContext? db)
    {
        if (db is null) return;
        foreach (var entry in db.ChangeTracker.Entries().Where(e =>
            e.State is EntityState.Added or EntityState.Modified or EntityState.Deleted))
        {
            var courtId = entry.Entity switch
            {
                Booking booking => booking.CourtId,
                CourtBlock block => block.CourtId,
                Court court => court.Id,
                _ => 0
            };
            if (courtId > 0) courts.Add(courtId);
            if (entry.State == EntityState.Modified && entry.Entity is Booking or CourtBlock)
                courts.Add(entry.OriginalValues.GetValue<int>("CourtId"));
        }
    }

    public void Clear() => courts.Clear();

    public async Task PublishAsync()
    {
        var changed = courts.ToArray();
        courts.Clear();
        foreach (var courtId in changed)
        {
            try
            {
                // Only the court ID is public; no booking or customer data is broadcast.
                await hub.Clients.Group(CourtScheduleHub.Group(courtId))
                    .SendAsync("ScheduleChanged", courtId);
            }
            catch (Exception error)
            {
                // A notification failure must not turn a committed booking into an error.
                logger.LogWarning(error, "Could not notify schedule change for court {CourtId}", courtId);
            }
        }
    }
}

public sealed class ScheduleSaveInterceptor(CourtScheduleNotifications notifications) : SaveChangesInterceptor
{
    public override ValueTask<InterceptionResult<int>> SavingChangesAsync(DbContextEventData eventData,
        InterceptionResult<int> result, CancellationToken cancellationToken = default)
    {
        notifications.Capture(eventData.Context);
        return ValueTask.FromResult(result);
    }

    public override async ValueTask<int> SavedChangesAsync(SaveChangesCompletedEventData eventData,
        int result, CancellationToken cancellationToken = default)
    {
        if (eventData.Context?.Database.CurrentTransaction is null) await notifications.PublishAsync();
        return result;
    }

    public override Task SaveChangesFailedAsync(DbContextErrorEventData eventData,
        CancellationToken cancellationToken = default)
    {
        notifications.Clear();
        return Task.CompletedTask;
    }
}

public sealed class ScheduleTransactionInterceptor(CourtScheduleNotifications notifications) : DbTransactionInterceptor
{
    public override Task TransactionCommittedAsync(DbTransaction transaction,
        TransactionEndEventData eventData, CancellationToken cancellationToken = default)
        => notifications.PublishAsync();

    public override Task TransactionRolledBackAsync(DbTransaction transaction,
        TransactionEndEventData eventData, CancellationToken cancellationToken = default)
    {
        notifications.Clear();
        return Task.CompletedTask;
    }
}
