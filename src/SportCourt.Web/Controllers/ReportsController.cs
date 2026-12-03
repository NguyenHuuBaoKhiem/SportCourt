using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models.Reports;
using SportCourt.Web.Services.Reports;

namespace SportCourt.Web.Controllers;

[Route("Reports")]
[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class ReportsController(SportCourtDbContext db) : Controller
{
    private async Task<PaymentReportPageModel> BuildAsync(DateOnly? from, DateOnly? to, int? sportId, int? courtId,
        string? group, CancellationToken ct)
    {
        var today = ReportDates.VietnamDate(DateTimeOffset.UtcNow);
        var start = from ?? new DateOnly(today.Year, today.Month, 1);
        var end = to ?? today;
        group ??= "day";
        var sports = await db.Sports.AsNoTracking().OrderBy(s => s.Id).Select(s => new ReportOption(s.Id, s.Name, null)).ToListAsync(ct);
        var courts = await (from c in db.Courts.AsNoTracking() join s in db.Sports on c.SportId equals s.Id
            orderby s.Id, c.FootballTeamSize, c.CourtNumber, c.Id
            select new ReportOption(c.Id, s.Name + (c.FootballTeamSize.HasValue ? " " + c.FootballTeamSize + " người" : "") + " - Sân số " + c.CourtNumber, c.SportId)).ToListAsync(ct);
        var queryError = ControllerContext.HttpContext is { } http ? ReportFilterValidation.ValidateQuery(http.Request.Query) : null;
        var error = queryError ?? (!ModelState.IsValid ? "Bộ lọc không hợp lệ. Vui lòng chọn lại." : ReportDates.Validate(start, end));
        if (error is null && group is not ("day" or "month")) error = "Chỉ hỗ trợ tổng hợp theo ngày hoặc tháng.";
        if (error is null && sportId.HasValue && !sports.Any(s => s.Id == sportId)) error = "Môn thể thao không tồn tại.";
        var court = courts.FirstOrDefault(c => c.Id == courtId);
        if (error is null && courtId.HasValue && (court is null || (sportId.HasValue && court.SportId != sportId)))
            error = "Sân không thuộc môn đã chọn hoặc không tồn tại.";
        var label = court?.Name ?? sports.FirstOrDefault(s => s.Id == sportId)?.Name ?? "Tất cả môn và sân";
        var report = error is null ? await AnalyticsReader.ReadAsync(db, new(start, end, sportId, courtId, group), ct) : null;
        return new() { From = start, To = end, SportId = sportId, CourtId = courtId, Group = group, ScopeLabel = label,
            Sports = sports, Courts = courts, Error = error, Report = report, Totals = report?.Totals };
    }

    [HttpGet("")]
    public async Task<IActionResult> Index([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] int? sportId, [FromQuery] int? courtId, [FromQuery] string? group, CancellationToken cancellationToken) =>
        View(await BuildAsync(from, to, sportId, courtId, group, cancellationToken));

    [HttpGet("Export")]
    public async Task<IActionResult> Export([FromQuery] DateOnly? from, [FromQuery] DateOnly? to,
        [FromQuery] int? sportId, [FromQuery] int? courtId, [FromQuery] string? group, CancellationToken cancellationToken)
    {
        var page = await BuildAsync(from, to, sportId, courtId, group, cancellationToken);
        if (page.Error is not null) return BadRequest(page.Error);
        return File(ReportCsv.Write(page.Report!, page.ScopeLabel), "text/csv; charset=utf-8",
            $"SportCourt-{page.From:yyyyMMdd}-{page.To:yyyyMMdd}.csv");
    }
}
