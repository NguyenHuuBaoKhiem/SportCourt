using System.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.ViewModels;

namespace SportCourt.Web.Controllers;

public class HomeController(SportCourtDbContext db) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var sports = await db.Sports.AsNoTracking()
            .OrderBy(s => s.Id)
            .Select(s => new SportChoiceViewModel { Id = s.Id, Name = s.Name })
            .ToListAsync(cancellationToken);
        var featuredCourts = await CustomerCourtCatalog.LoadCardsAsync(db,
            db.Courts.AsNoTracking().Where(c => c.Status == "active")
                .OrderBy(c => c.Id).Take(6), cancellationToken);

        return View(new LandingViewModel
        {
            Sports = sports,
            FeaturedCourts = featuredCourts,
            ActiveCourtCount = await db.Courts.AsNoTracking().CountAsync(c => c.Status == "active", cancellationToken),
            CompletedBookingCount = await db.Bookings.AsNoTracking().CountAsync(b => b.Status == "completed", cancellationToken)
        });
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error() =>
        View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
}

