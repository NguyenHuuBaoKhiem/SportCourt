using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using SportCourt.Web.Data;
using SportCourt.Web.Services.Reports;

namespace SportCourt.Web.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class AdminHomeController(SportCourtDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(int days = 7, CancellationToken cancellationToken = default)
    {
        var query = ControllerContext.HttpContext?.Request.Query;
        if (!ModelState.IsValid || days is not (7 or 14) ||
            (query is not null && query.TryGetValue("days", out var values) && (values.Count != 1 || values[0] is not ("7" or "14"))))
            return BadRequest("Khoảng Tổng quan không hợp lệ. Chỉ chọn 7 hoặc 14 ngày.");
        return View(await OverviewReader.ReadAsync(db, days, cancellationToken));
    }
}
