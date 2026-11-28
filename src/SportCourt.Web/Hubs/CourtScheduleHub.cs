using Microsoft.AspNetCore.SignalR;

namespace SportCourt.Web.Hubs;

public sealed class CourtScheduleHub : Hub
{
    public static string Group(int courtId) => $"court:{courtId}";

    public Task WatchCourt(int courtId)
    {
        if (courtId <= 0) throw new HubException("Invalid court.");
        return Groups.AddToGroupAsync(Context.ConnectionId, Group(courtId));
    }
}
