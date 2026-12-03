namespace SportCourt.Web.Models.Reports;

public sealed class PaymentReportPageModel
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
    public int? SportId { get; init; }
    public int? CourtId { get; init; }
    public string Group { get; init; } = "day";
    public string ScopeLabel { get; init; } = "Tất cả môn và sân";
    public IReadOnlyList<ReportOption> Sports { get; init; } = [];
    public IReadOnlyList<ReportOption> Courts { get; init; } = [];
    public AnalyticsReport? Report { get; init; }
    public string? Error { get; init; }
    public PaymentReportTotals? Totals { get; init; }
}

public sealed record PaymentReportTotals(
    int PendingBookings,
    int ConfirmedBookings,
    int CompletedBookings,
    int CancelledBookings,
    decimal ReceivedAmount,
    decimal VnpayReceivedAmount,
    decimal CancelledBookingVnpayAmount,
    decimal OtherReceivedAmount,
    decimal RemainingAmount);
