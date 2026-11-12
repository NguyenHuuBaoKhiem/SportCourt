using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.ViewModels;

namespace SportCourt.Web.Controllers;

public class CourtsController(SportCourtDbContext db) : Controller
{
    public async Task<IActionResult> Index(int? sportId, CancellationToken cancellationToken)
    {
        var sports = await db.Sports.AsNoTracking().OrderBy(s => s.Id)
            .Select(s => new SportChoiceViewModel { Id = s.Id, Name = s.Name })
            .ToListAsync(cancellationToken);

        var showSportFilters = await db.Courts.AsNoTracking()
            .Where(c => c.Status == "active")
            .GroupBy(c => c.SportId)
            .AnyAsync(group => group.Count() > 1, cancellationToken);

        var query = db.Courts.AsNoTracking().Where(c => c.Status == "active");
        if (sportId.HasValue)
            query = query.Where(c => c.SportId == sportId.Value);

        var courts = await CustomerCourtCatalog.LoadCardsAsync(db,
            query.OrderBy(c => c.Name).ThenBy(c => c.Id), cancellationToken);

        return View(new CustomerCourtListViewModel
        {
            Sports = sports,
            SelectedSportId = sportId,
            ShowSportFilters = showSportFilters,
            Courts = courts
        });
    }

    public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
    {
        var court = await (
            from item in db.Courts.AsNoTracking()
            join sport in db.Sports.AsNoTracking() on item.SportId equals sport.Id
            where item.Id == id && item.Status == "active"
            select new CustomerCourtDetailsViewModel
            {
                Id = item.Id,
                Name = item.Name,
                SportName = sport.Name,
                Location = item.Location,
                Description = item.Description,
                HourlyRate = item.HourlyRate
            }).FirstOrDefaultAsync(cancellationToken);
        if (court is null) return NotFound();

        court.Images = await db.CourtImages.AsNoTracking()
            .Where(i => i.CourtId == id)
            .OrderBy(i => i.SortOrder).ThenBy(i => i.Id)
            .Select(i => new CustomerCourtImageViewModel
            {
                ImageUrl = i.ImageUrl,
                AltText = i.AltText
            }).ToListAsync(cancellationToken);
        court.OpeningHours = await db.CourtOpeningHours.AsNoTracking()
            .Where(h => h.CourtId == id)
            .OrderBy(h => h.DayOfWeek)
            .Select(h => new CustomerOpeningHourViewModel
            {
                DayOfWeek = h.DayOfWeek,
                OpensAt = h.OpensAt,
                ClosesAt = h.ClosesAt
            }).ToListAsync(cancellationToken);

        return View(court);
    }
}
