using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Models;
using SportCourt.Web.ViewModels;

namespace SportCourt.Web.Data;

public static class CustomerCourtCatalog
{
    public static async Task<IReadOnlyList<CustomerCourtCardViewModel>> LoadCardsAsync(
        SportCourtDbContext db, IQueryable<Court> courts, CancellationToken cancellationToken)
    {
        var cards = await (
            from court in courts
            join sport in db.Sports.AsNoTracking() on court.SportId equals sport.Id
            select new CustomerCourtCardViewModel
            {
                Id = court.Id,
                Name = "Sân số " + court.CourtNumber,
                SportName = sport.Name,
                SportCode = sport.Code,
                FootballTeamSize = court.FootballTeamSize,
                HourlyRate = court.HourlyRate
            }).ToListAsync(cancellationToken);

        if (cards.Count == 0) return cards;

        var courtIds = cards.Select(c => c.Id).ToArray();
        var images = await db.CourtImages.AsNoTracking()
            .Where(i => courtIds.Contains(i.CourtId))
            .OrderBy(i => i.SortOrder).ThenBy(i => i.Id)
            .Select(i => new { i.CourtId, i.ImageUrl, i.AltText })
            .ToListAsync(cancellationToken);

        var firstImages = images.GroupBy(i => i.CourtId)
            .ToDictionary(g => g.Key, g => g.First());
        foreach (var card in cards)
        {
            if (firstImages.TryGetValue(card.Id, out var image))
            {
                card.ImageUrl = image.ImageUrl;
                card.ImageAltText = image.AltText;
            }
        }

        return cards;
    }
}
