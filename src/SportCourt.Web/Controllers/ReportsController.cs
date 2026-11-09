using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportCourt.Web.Data;
using SportCourt.Web.Models.Reports;
using SportCourt.Web.Services.Reports;

namespace SportCourt.Web.Controllers;

[Route("Reports")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReportsController(SportCourtDbContext db) : Controller
{
    private static readonly TimeZoneInfo Vietnam = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");

    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, Vietnam).DateTime);
        var start = from ?? new DateOnly(today.Year, today.Month, 1);
        var end = to ?? today;
        var page = new PaymentReportPageModel { From = start, To = end };

        if (!ModelState.IsValid || start > end || end == DateOnly.MaxValue ||
            end.DayNumber - start.DayNumber > 366)
        {
            return View(new PaymentReportPageModel
            {
                From = start,
                To = end,
                Error = "Chọn khoảng ngày hợp lệ, tối đa 366 ngày."
            });
        }

        return View(new PaymentReportPageModel
        {
            From = start,
            To = end,
            Totals = await PaymentReportReader.ReadAsync(db, start, end, cancellationToken)
        });
    }
}
