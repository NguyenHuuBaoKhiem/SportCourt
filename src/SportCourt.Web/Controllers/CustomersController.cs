using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Services;
using SportCourt.Web.ViewModels;

namespace SportCourt.Web.Controllers;

[Authorize]
[ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
public sealed class CustomersController(SportCourtDbContext db) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index([FromQuery] string? q, CancellationToken cancellationToken)
    {
        var search = q?.Trim() ?? "";
        var customers = db.Customers.AsNoTracking();

        if (search.Length > 0)
        {
            var normalizedPhone = BookingService.NormalizePhone(search);
            var isFormattedPhone = normalizedPhone.Length > 0 && normalizedPhone.Length < search.Length &&
                search.All(character => char.IsAsciiDigit(character) || char.IsWhiteSpace(character) ||
                    character is '+' or '-' or '.' or '(' or ')');

            customers = customers.Where(customer => customer.FullName.Contains(search) ||
                customer.Phone.Contains(search) || (isFormattedPhone && customer.Phone.Contains(normalizedPhone)));
        }

        var results = await customers.OrderBy(customer => customer.FullName).ThenBy(customer => customer.Id)
            .Select(customer => new CustomerListItem(customer.Id, customer.FullName, customer.Phone, customer.Email))
            .ToListAsync(cancellationToken);

        return View(new CustomersIndexViewModel(search, results));
    }

    [HttpGet]
    public async Task<IActionResult> Details([FromRoute] int id, CancellationToken cancellationToken)
    {
        var customer = await db.Customers.AsNoTracking()
            .SingleOrDefaultAsync(customer => customer.Id == id, cancellationToken);
        if (customer is null)
        {
            return NotFound();
        }

        var history = await (from booking in db.Bookings.AsNoTracking()
            join court in db.Courts.AsNoTracking() on booking.CourtId equals court.Id
            join sport in db.Sports on court.SportId equals sport.Id
            where booking.CustomerId == id
            orderby booking.CreatedAt descending, booking.Id descending
            select new CustomerBookingHistoryItem(booking.BookingCode, sport.Name + (court.FootballTeamSize.HasValue ? " " + court.FootballTeamSize + " người" : "") + " - Sân số " + court.CourtNumber, booking.StartsAt,
                booking.EndsAt, booking.Status, booking.TotalAmount)).ToListAsync(cancellationToken);

        return View(new CustomerDetailsViewModel(customer.Id, customer.FullName, customer.Phone,
            customer.Email, customer.Notes, history));
    }

    [HttpGet]
    public async Task<IActionResult> Edit([FromRoute] int id, CancellationToken cancellationToken)
    {
        var model = await db.Customers.AsNoTracking()
            .Where(customer => customer.Id == id)
            .Select(customer => new CustomerEditViewModel(customer.Id, customer.Phone, new CustomerEditInput
            {
                FullName = customer.FullName,
                Email = customer.Email,
                Notes = customer.Notes
            })).SingleOrDefaultAsync(cancellationToken);

        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit([FromRoute] int id, [Bind(Prefix = "Input")] CustomerEditInput input,
        CancellationToken cancellationToken)
    {
        var customer = await db.Customers.FindAsync([id], cancellationToken);
        if (customer is null)
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return View(new CustomerEditViewModel(id, customer.Phone, input));
        }

        customer.FullName = input.FullName.Trim();
        customer.Email = string.IsNullOrWhiteSpace(input.Email) ? null : input.Email.Trim();
        customer.Notes = string.IsNullOrWhiteSpace(input.Notes) ? null : input.Notes.Trim();

        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            return NotFound();
        }

        TempData["CustomerSuccess"] = "Đã cập nhật hồ sơ khách hàng.";
        return RedirectToAction(nameof(Details), new { id });
    }
}
