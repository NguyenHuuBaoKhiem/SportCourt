using System.Globalization;
using System.Text;
using SportCourt.Web.Models.Reports;

namespace SportCourt.Web.Services.Reports;

public static class ReportCsv
{
    public static string Cell(string? value)
    {
        value ??= "";
        // Excel must treat user-supplied labels as text, never formulas.
        var first = value.TrimStart().FirstOrDefault();
        if (first is '=' or '+' or '-' or '@' || value.StartsWith('\t') || value.StartsWith('\r') || value.StartsWith('\n')) value = "'" + value;
        return "\"" + value.Replace("\"", "\"\"") + "\"";
    }
    public static byte[] Write(AnalyticsReport report, string scopeLabel)
    {
        var csv = new StringBuilder();
        void Row(params string[] cells) => csv.AppendLine(string.Join(",", cells.Select(Cell)));
        string N(decimal value) => value.ToString("0.##", CultureInfo.InvariantCulture);
        Row("SportCourt - Báo cáo", scopeLabel);
        Row("Từ ngày", report.Scope.From.ToString("yyyy-MM-dd"), "Đến ngày", report.Scope.To.ToString("yyyy-MM-dd"));
        Row("Cập nhật (UTC+7)", report.UpdatedAt.ToOffset(ReportDates.VietnamOffset).ToString("yyyy-MM-dd HH:mm:ss"));
        Row("Tiền theo ngày ghi nhận thu; đơn theo ngày tạo; giờ sân theo ngày bắt đầu chơi. Trạng thái và dư nợ là hiện tại.");
        Row("Tổng thực thu (VND)", N(report.Totals.ReceivedAmount));
        Row("Thu từ đơn hiện đã hủy (VND), nằm trong tổng thực thu", N(report.CancelledReceivedAmount));
        Row("Còn phải thu hiện tại của đơn confirmed/completed tạo trong kỳ (VND)", N(report.Totals.RemainingAmount));
        Row("Số đơn tạo trong kỳ", report.CreatedBookings.ToString(CultureInfo.InvariantCulture));
        Row("Không phải báo cáo lợi nhuận; chưa có dữ liệu hoàn tiền hoặc chi phí.");
        Row(); Row("Kỳ", "Thực thu (VND)", "Trong đó: đơn hiện đã hủy (VND)", "Số khoản thu");
        foreach (var p in report.Periods) Row(report.PeriodLabel(p.Date), N(p.Amount), N(p.CancelledAmount), p.Transactions.ToString());
        Row(); Row("Phương thức", "Thực thu (VND)", "Số khoản thu");
        foreach (var method in report.Methods) Row(method.Label, N(method.Amount), method.Transactions.ToString());
        Row(); Row("Trạng thái hiện tại", "Số đơn tạo trong kỳ");
        Row("Chờ cọc", report.Totals.PendingBookings.ToString()); Row("Đã xác nhận", report.Totals.ConfirmedBookings.ToString());
        Row("Hoàn thành", report.Totals.CompletedBookings.ToString()); Row("Đã hủy", report.Totals.CancelledBookings.ToString());
        Row(); Row("Sân (tên hiện tại)", "Môn", "Đơn tạo trong kỳ", "Thực thu theo ngày thu (VND)", "Đơn hợp lệ theo ngày chơi", "Giờ sân đã đặt");
        foreach (var c in report.Courts) Row(c.Name, c.Sport, c.CreatedBookings.ToString(), N(c.Received), c.PlayedBookings.ToString(), N(c.BookedHours));
        return new UTF8Encoding(true).GetPreamble().Concat(Encoding.UTF8.GetBytes(csv.ToString())).ToArray();
    }
}
