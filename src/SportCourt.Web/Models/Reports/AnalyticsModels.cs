using System.Globalization;

namespace SportCourt.Web.Models.Reports;

public sealed record ReportScope(DateOnly From, DateOnly To, int? SportId = null, int? CourtId = null, string Group = "day");
public sealed record ReportOption(int Id, string Name, int? SportId = null);
public sealed record CashPeriod(DateOnly Date, decimal Amount, decimal CancelledAmount, int Transactions);
public sealed record PaymentMethodTotal(string Method, decimal Amount, int Transactions)
{
    public string Label => Method switch { "vnpay" => "VNPay", "cash" => "Tiền mặt", "transfer" => "Chuyển khoản", _ => "Khác" };
}
public sealed record CourtReportRow(int CourtId, string Name, string Sport, int CreatedBookings,
    decimal Received, int PlayedBookings, decimal BookedHours);
public sealed record AnalyticsReport(ReportScope Scope, DateTimeOffset UpdatedAt, PaymentReportTotals Totals,
    IReadOnlyList<CashPeriod> Periods, IReadOnlyList<PaymentMethodTotal> Methods, IReadOnlyList<CourtReportRow> Courts,
    int ReceivedTransactions, int CancelledPaidBookings, int ExpiredPendingBookings)
{
    public int CreatedBookings => Totals.PendingBookings + Totals.ConfirmedBookings + Totals.CompletedBookings + Totals.CancelledBookings;
    public decimal CancelledReceivedAmount => Periods.Sum(p => p.CancelledAmount);
    public decimal BookedHours => Courts.Sum(c => c.BookedHours);
    public string PeriodLabel(DateOnly date) => date.ToString(Scope.Group == "month" ? "MM/yyyy" : "dd/MM/yyyy", CultureInfo.InvariantCulture);
}
