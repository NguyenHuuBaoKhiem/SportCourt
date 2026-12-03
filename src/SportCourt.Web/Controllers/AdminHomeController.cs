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
    public async Task<IActionResult> Index(int days = 7, CancellationToken cancellationToken = default) =>
        View(await OverviewReader.ReadAsync(db, days, cancellationToken));
}
