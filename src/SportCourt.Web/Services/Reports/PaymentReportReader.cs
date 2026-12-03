using SportCourt.Web.Data;
using SportCourt.Web.Models.Reports;

namespace SportCourt.Web.Services.Reports;

public static class PaymentReportReader
{
    public static async Task<PaymentReportTotals> ReadAsync(SportCourtDbContext db, DateOnly from, DateOnly to,
        CancellationToken cancellationToken = default) =>
        (await AnalyticsReader.ReadAsync(db, new ReportScope(from, to), cancellationToken)).Totals;
}
