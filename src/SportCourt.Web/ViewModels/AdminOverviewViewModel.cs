using SportCourt.Web.Models;
using SportCourt.Web.Models.Reports;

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
    public DateTimeOffset UpdatedAt { get; init; }
    public AnalyticsReport? CashTrend { get; init; }
    public int TodayPlayingBookings { get; init; }
    public int TodayScheduleCount { get; init; }
    public decimal TodayBookedHours { get; init; }
    public int UnpaidEndedBookings { get; init; }
    public int UncompletedBookings { get; init; }
    public int CancelledPaidBookings { get; init; }
    public decimal CancelledReceived { get; init; }
    public int ExpiredPending { get; init; }
    public IReadOnlyList<BookingSummaryViewModel> TodaySchedule { get; init; } = [];
    public int Confirmed => Activity.Sum(day => day.Confirmed);
    public int Pending => Activity.Sum(day => day.Pending);
    public int Cancelled => Activity.Sum(day => day.Cancelled);
    public int Total => Confirmed + Pending + Cancelled;
}

public sealed record AdminBookingDay(DateOnly Date, int Confirmed, int Pending, int Cancelled)
{
    public int Total => Confirmed + Pending + Cancelled;
}
