using Microsoft.AspNetCore.Mvc;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.Services;

namespace SportCourt.Web.Controllers;

public class BookingsController(SportCourtDbContext db) : Controller
{
    private readonly BookingService service = new(db);

    [HttpGet]
    public async Task<IActionResult> Create(int courtId, DateOnly? date, CancellationToken ct)
    {
        var selectedDate = date ?? DateOnly.FromDateTime(BookingService.VietnamNow.DateTime);
        var model = await service.GetCreateAsync(courtId, selectedDate, ct);
        return model is null ? NotFound() : View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(BookingCreateViewModel input, CancellationToken ct)
    {
        if (input.EndHour <= input.StartHour) ModelState.AddModelError(nameof(input.EndHour), "Giờ kết thúc phải sau giờ bắt đầu.");
        if (!ModelState.IsValid)
        {
            await PopulateAsync(input, ct);
            return View(input);
        }
        try
        {
            var (booking, error) = await service.CreateAsync(input, ct);
            if (booking is not null)
            {
                TempData["BookingResultId"] = booking.Id;
                return RedirectToAction(nameof(Result));
            }
            ModelState.AddModelError("", error ?? "Không thể tạo đơn.");
        }
        catch (Exception ex) when (ex is Microsoft.EntityFrameworkCore.DbUpdateException or Microsoft.Data.SqlClient.SqlException ||
            ex.GetBaseException() is Microsoft.Data.SqlClient.SqlException { Number: 1205 or 2601 or 2627 })
        {
            db.ChangeTracker.Clear();
            ModelState.AddModelError("", "Lịch hoặc thông tin khách vừa thay đổi. Vui lòng thử lại.");
        }
        await PopulateAsync(input, ct);
        return View(input);
    }

    [HttpGet]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Availability(int courtId, DateOnly date, CancellationToken ct)
    {
        var model = await service.GetCreateAsync(courtId, date, ct);
        return model is null ? NotFound() : Json(new { model.Slots, model.HourlyRate });
    }

    [HttpGet]
    public async Task<IActionResult> Result(CancellationToken ct)
    {
        if (TempData.Peek("BookingResultId") is not int id) return RedirectToAction("Index", "Home");
        await service.ExpirePendingAsync(null, ct);
        var result = await service.GetSummaryAsync(id, ct);
        return result is null ? NotFound() : View(result);
    }

    private async Task PopulateAsync(BookingCreateViewModel input, CancellationToken ct)
    {
        var current = await service.GetCreateAsync(input.CourtId, input.Date, ct);
        if (current is null) return;
        input.CourtName = current.CourtName;
        input.HourlyRate = current.HourlyRate;
        input.QuotedHourlyRate = current.QuotedHourlyRate;
        input.Slots = current.Slots;
    }
}
