using SportCourt.Web.Models;

namespace SportCourt.Web.ViewModels;

public sealed record AdminOverviewViewModel(
    DateOnly Today,
    int Days,
    int TodayBookings,
    int ActiveCourts,
    int PendingBookings,
    decimal TodayRevenue,
    IReadOnlyList<AdminBookingDay> Activity,
    IReadOnlyList<BookingSummaryViewModel> RecentBookings)
{
    public int Confirmed => Activity.Sum(day => day.Confirmed);
    public int Pending => Activity.Sum(day => day.Pending);
    public int Cancelled => Activity.Sum(day => day.Cancelled);
    public int Total => Confirmed + Pending + Cancelled;
}

public sealed record AdminBookingDay(DateOnly Date, int Confirmed, int Pending, int Cancelled)
{
    public int Total => Confirmed + Pending + Cancelled;
}
