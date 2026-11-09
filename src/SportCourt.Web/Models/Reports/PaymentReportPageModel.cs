namespace SportCourt.Web.Models.Reports;

public sealed class PaymentReportPageModel
{
    public DateOnly From { get; init; }
    public DateOnly To { get; init; }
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
