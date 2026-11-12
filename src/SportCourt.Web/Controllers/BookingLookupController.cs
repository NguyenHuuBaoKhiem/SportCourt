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

        var code = model.BookingCode.Trim();
        var phone = BookingService.NormalizePhone(model.Phone);
        if (code.Length > 20 || phone.Length is 0 or > 20)
        {
            model.NotFound = true;
            return View(model);
        }

        var match = await (from booking in db.Bookings.AsNoTracking()
            join customer in db.Customers on booking.CustomerId equals customer.Id
            join court in db.Courts on booking.CourtId equals court.Id
            join sport in db.Sports on court.SportId equals sport.Id
            where booking.BookingCode == code && customer.Phone == phone
            select new
            {
                booking.Id,
                booking.StartsAt,
                booking.EndsAt,
                CourtName = court.Name,
                SportName = sport.Name,
                HasPayments = db.Payments.Any(payment => payment.BookingId == booking.Id)
            }).SingleOrDefaultAsync(cancellationToken);

        if (match is not null)
        {
            var now = DateTimeOffset.UtcNow;
            var summary = await PaymentSummaryReader.GetAsync(db, match.Id, now, cancellationToken);
            if (summary is not null)
            {
                var status = summary.BookingStatus == "pending" && now >= summary.HoldExpiresAt
                    ? "expired"
                    : summary.BookingStatus;

                model.Result = new BookingLookupResult(match.CourtName, match.SportName,
                    match.StartsAt, match.EndsAt, status, summary,
                    summary.CanStartDeposit && !match.HasPayments ? phone : null);
                return View(model);
            }
        }

        model.NotFound = true;
        return View(model);
    }
}
