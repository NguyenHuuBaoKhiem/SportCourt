using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.ViewModels;

namespace SportCourt.Web.Controllers;

[Authorize]
public class AdminCourtsController(SportCourtDbContext db) : Controller
{
    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var courts = await (
            from court in db.Courts.AsNoTracking()
            join sport in db.Sports.AsNoTracking() on court.SportId equals sport.Id
            orderby court.Id descending
            select new AdminCourtListItemViewModel
            {
                Id = court.Id,
                Name = court.Name,
                SportName = sport.Name,
                Location = court.Location,
                HourlyRate = court.HourlyRate,
                Status = court.Status
            }).ToListAsync(cancellationToken);

        return View(courts);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var model = new AdminCourtFormViewModel();
        await PopulateSportsAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AdminCourtFormViewModel model, CancellationToken cancellationToken)
    {
        await ValidateCourtAsync(model, cancellationToken);
        if (!ModelState.IsValid)
        {
            await PopulateSportsAsync(model, cancellationToken);
            return View(model);
        }

        await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
        var court = new Court
        {
            SportId = model.SportId,
            Name = model.Name.Trim(),
            Location = model.Location.Trim(),
            Description = NormalizeOptional(model.Description),
            HourlyRate = model.HourlyRate!.Value,
            Status = "active",
            CreatedAt = DateTimeOffset.UtcNow
        };
        db.Courts.Add(court);
        await db.SaveChangesAsync(cancellationToken);

        for (byte day = 0; day < 7; day++)
        {
            db.CourtOpeningHours.Add(new CourtOpeningHour
            {
                CourtId = court.Id,
                DayOfWeek = day,
                OpensAt = new TimeOnly(6, 0),
                ClosesAt = new TimeOnly(22, 0)
            });
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        TempData["Success"] = "Đã thêm sân.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
    {
        var court = await db.Courts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (court is null) return NotFound();

        var model = new AdminCourtFormViewModel
        {
            Id = court.Id,
            SportId = court.SportId,
            Name = court.Name,
            Location = court.Location,
            Description = court.Description,
            HourlyRate = court.HourlyRate
        };
        await PopulateSportsAsync(model, cancellationToken);
        await PopulateCourtDetailsAsync(model, id, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(int id, AdminCourtFormViewModel model, CancellationToken cancellationToken)
    {
        var court = await db.Courts.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (court is null) return NotFound();

        await ValidateCourtAsync(model, cancellationToken);
        if (!ModelState.IsValid)
        {
            model.Id = id;
            await PopulateSportsAsync(model, cancellationToken);
            await PopulateCourtDetailsAsync(model, id, cancellationToken);
            return View(model);
        }

        court.SportId = model.SportId;
        court.Name = model.Name.Trim();
        court.Location = model.Location.Trim();
        court.Description = NormalizeOptional(model.Description);
        court.HourlyRate = model.HourlyRate!.Value;
        await db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Đã cập nhật sân.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> AddImage(int courtId, CancellationToken cancellationToken)
    {
        if (!await db.Courts.AnyAsync(c => c.Id == courtId, cancellationToken)) return NotFound();
        return View(new AdminCourtImageFormViewModel { CourtId = courtId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddImage(int courtId, AdminCourtImageFormViewModel model, CancellationToken cancellationToken)
    {
        if (!await db.Courts.AnyAsync(c => c.Id == courtId, cancellationToken)) return NotFound();
        model.CourtId = courtId;
        ValidateImage(model);
        if (!ModelState.IsValid) return View(model);

        db.CourtImages.Add(new CourtImage
        {
            CourtId = courtId,
            ImageUrl = model.ImageUrl.Trim(),
            AltText = NormalizeOptional(model.AltText),
            SortOrder = model.SortOrder
        });
        await db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Đã thêm ảnh sân.";
        return RedirectToAction(nameof(Edit), new { id = courtId });
    }

    [HttpGet]
    public async Task<IActionResult> EditImage(int id, CancellationToken cancellationToken)
    {
        var image = await db.CourtImages.AsNoTracking()
            .FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
        if (image is null) return NotFound();

        return View(new AdminCourtImageFormViewModel
        {
            Id = image.Id,
            CourtId = image.CourtId,
            ImageUrl = image.ImageUrl,
            AltText = image.AltText,
            SortOrder = image.SortOrder
        });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EditImage(int id, AdminCourtImageFormViewModel model, CancellationToken cancellationToken)
    {
        var image = await db.CourtImages.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
        if (image is null) return NotFound();
        model.Id = id;
        model.CourtId = image.CourtId;
        ValidateImage(model);
        if (!ModelState.IsValid) return View(model);

        image.ImageUrl = model.ImageUrl.Trim();
        image.AltText = NormalizeOptional(model.AltText);
        image.SortOrder = model.SortOrder;
        await db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Đã cập nhật ảnh sân.";
        return RedirectToAction(nameof(Edit), new { id = image.CourtId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteImage(int id, CancellationToken cancellationToken)
    {
        var image = await db.CourtImages.FirstOrDefaultAsync(i => i.Id == id, cancellationToken);
        if (image is null) return NotFound();

        var courtId = image.CourtId;
        db.CourtImages.Remove(image);
        await db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Đã xóa ảnh sân.";
        return RedirectToAction(nameof(Edit), new { id = courtId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ToggleStatus(int id, CancellationToken cancellationToken)
    {
        var court = await db.Courts.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
        if (court is null) return NotFound();

        court.Status = court.Status == "active" ? "inactive" : "active";
        await db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = court.Status == "active" ? "Đã bật sân." : "Đã tạm ngừng sân.";
        return RedirectToAction(nameof(Index));
    }

    private async Task ValidateCourtAsync(AdminCourtFormViewModel model, CancellationToken cancellationToken)
    {
        if (model.SportId > 0 && !await db.Sports.AnyAsync(s => s.Id == model.SportId, cancellationToken))
            ModelState.AddModelError(nameof(model.SportId), "Môn thể thao không tồn tại.");

        if (model.HourlyRate is decimal rate && (rate <= 0 || rate != decimal.Truncate(rate) || rate > 9_999_999_999m))
            ModelState.AddModelError(nameof(model.HourlyRate), "Giá phải là số nguyên VND lớn hơn 0 và không vượt quá 9.999.999.999.");

        if (string.IsNullOrWhiteSpace(model.Name))
            ModelState.AddModelError(nameof(model.Name), "Vui lòng nhập tên sân.");
        if (string.IsNullOrWhiteSpace(model.Location))
            ModelState.AddModelError(nameof(model.Location), "Vui lòng nhập vị trí sân.");
    }

    private async Task PopulateSportsAsync(AdminCourtFormViewModel model, CancellationToken cancellationToken)
    {
        model.Sports = await db.Sports.AsNoTracking().OrderBy(s => s.Id)
            .Select(s => new SelectListItem(s.Name, s.Id.ToString()))
            .ToListAsync(cancellationToken);
    }

    private async Task PopulateCourtDetailsAsync(AdminCourtFormViewModel model, int courtId, CancellationToken cancellationToken)
    {
        model.Images = await db.CourtImages.AsNoTracking()
            .Where(i => i.CourtId == courtId)
            .OrderBy(i => i.SortOrder).ThenBy(i => i.Id)
            .Select(i => new AdminCourtImageListItemViewModel
            {
                Id = i.Id,
                ImageUrl = i.ImageUrl,
                AltText = i.AltText,
                SortOrder = i.SortOrder
            }).ToListAsync(cancellationToken);

        model.OpeningHours = await db.CourtOpeningHours.AsNoTracking()
            .Where(h => h.CourtId == courtId)
            .OrderBy(h => h.DayOfWeek)
            .Select(h => new AdminCourtOpeningHourViewModel
            {
                DayOfWeek = h.DayOfWeek,
                OpensAt = h.OpensAt,
                ClosesAt = h.ClosesAt
            }).ToListAsync(cancellationToken);
    }

    private void ValidateImage(AdminCourtImageFormViewModel model)
    {
        if (string.IsNullOrWhiteSpace(model.ImageUrl) ||
            !Uri.TryCreate(model.ImageUrl.Trim(), UriKind.Absolute, out var url) ||
            (url.Scheme != Uri.UriSchemeHttp && url.Scheme != Uri.UriSchemeHttps))
        {
            ModelState.AddModelError(nameof(model.ImageUrl), "URL ảnh phải là địa chỉ HTTP hoặc HTTPS hợp lệ.");
        }
    }

    private static string? NormalizeOptional(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}
