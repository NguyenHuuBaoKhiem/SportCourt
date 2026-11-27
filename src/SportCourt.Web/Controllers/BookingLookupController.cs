using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Services;
using SportCourt.Web.Services.Payments;
using SportCourt.Web.ViewModels;

namespace SportCourt.Web.Controllers;

[AllowAnonymous]
[Route("BookingLookup")]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class BookingLookupController(SportCourtDbContext db) : Controller
{
    [HttpGet]
    public IActionResult Index() => View(new BookingLookupViewModel());

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index([FromForm] BookingLookupViewModel model,
        CancellationToken cancellationToken)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        var phone = BookingService.NormalizePhone(model.Phone);
        if (!BookingService.IsValidVietnamPhone(phone))
        {
            ModelState.AddModelError(nameof(model.Phone), "Vui lòng nhập số điện thoại hợp lệ đã dùng khi đặt sân.");
            return View(model);
        }

        var matches = await (from booking in db.Bookings.AsNoTracking()
            join customer in db.Customers on booking.CustomerId equals customer.Id
            join court in db.Courts on booking.CourtId equals court.Id
            join sport in db.Sports on court.SportId equals sport.Id
            where customer.Phone == phone
            orderby booking.CreatedAt descending, booking.Id descending
            select new
            {
                booking.Id,
                booking.StartsAt,
                booking.EndsAt,
                CourtName = "Sân số " + court.CourtNumber,
                SportName = sport.Name + (court.FootballTeamSize.HasValue ? " " + court.FootballTeamSize + " người" : ""),
                HasPayments = db.Payments.Any(payment => payment.BookingId == booking.Id)
            }).ToListAsync(cancellationToken);

        var now = DateTimeOffset.UtcNow;
        var summaries = (await PaymentSummaryReader.GetManyAsync(db,
            matches.Select(match => match.Id).ToArray(), now, cancellationToken))
            .ToDictionary(summary => summary.BookingId);
        var results = new List<BookingLookupResult>();
        foreach (var match in matches)
        {
            if (summaries.TryGetValue(match.Id, out var summary))
            {
                var status = summary.BookingStatus == "pending" && now >= summary.HoldExpiresAt
                    ? "expired"
                    : summary.BookingStatus;

                results.Add(new BookingLookupResult(match.CourtName, match.SportName,
                    match.StartsAt, match.EndsAt, status, summary,
                    summary.CanStartDeposit && !match.HasPayments ? phone : null));
            }
        }

        model.Results = results;
        model.NotFound = results.Count == 0;
        return View(model);
    }
}
