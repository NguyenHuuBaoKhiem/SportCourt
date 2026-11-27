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
                Name = "Sân số " + court.CourtNumber,
                SportName = sport.Name,
                SportCode = sport.Code,
                FootballTeamSize = court.FootballTeamSize,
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
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
            await ValidateCourtAsync(model, cancellationToken);
            await ValidateNumberAsync(model, null, cancellationToken);
            if (!ModelState.IsValid)
            {
                await PopulateSportsAsync(model, cancellationToken);
                return View(model);
            }

            var court = new Court
            {
                SportId = model.SportId,
                FootballTeamSize = model.FootballTeamSize,
                CourtNumber = model.CourtNumber!.Value,
                Name = $"Sân số {model.CourtNumber}",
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
        catch (Exception ex) when (IsNumberConflict(ex))
        {
            ModelState.AddModelError(nameof(model.CourtNumber), "Số sân vừa được người khác sử dụng. Vui lòng kiểm tra lại và thử lại.");
            await PopulateSportsAsync(model, cancellationToken);
            return View(model);
        }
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
            FootballTeamSize = court.FootballTeamSize,
            CourtNumber = court.CourtNumber,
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
        try
        {
            await using var transaction = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, cancellationToken);
            var court = await db.Courts.FirstOrDefaultAsync(c => c.Id == id, cancellationToken);
            if (court is null) return NotFound();

            await ValidateCourtAsync(model, cancellationToken);
            await ValidateNumberAsync(model, court, cancellationToken);
            if (!ModelState.IsValid)
            {
                model.Id = id;
                await PopulateSportsAsync(model, cancellationToken);
                await PopulateCourtDetailsAsync(model, id, cancellationToken);
                return View(model);
            }

            court.SportId = model.SportId;
            court.FootballTeamSize = model.FootballTeamSize;
            court.CourtNumber = model.CourtNumber!.Value;
            court.Description = NormalizeOptional(model.Description);
            court.HourlyRate = model.HourlyRate!.Value;
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            TempData["Success"] = "Đã cập nhật sân.";
            return RedirectToAction(nameof(Index));
        }
        catch (Exception ex) when (IsNumberConflict(ex))
        {
            ModelState.AddModelError(nameof(model.CourtNumber), "Số sân vừa được người khác sử dụng. Vui lòng kiểm tra lại và thử lại.");
            model.Id = id;
            await PopulateCourtDetailsAsync(model, id, cancellationToken);
            await PopulateSportsAsync(model, cancellationToken);
            return View(model);
        }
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
        var sportCode = await db.Sports.Where(s => s.Id == model.SportId)
            .Select(s => s.Code).SingleOrDefaultAsync(cancellationToken);
        if (sportCode == "football")
        {
            if (model.FootballTeamSize is not (5 or 7 or 11))
                ModelState.AddModelError(nameof(model.FootballTeamSize), "Vui lòng chọn sân 5, sân 7 hoặc sân 11.");
        }
        else
        {
            model.FootballTeamSize = null;
            ModelState.Remove(nameof(model.FootballTeamSize));
        }

        if (model.SportId > 0 && sportCode is null)
            ModelState.AddModelError(nameof(model.SportId), "Môn thể thao không tồn tại.");

        if (model.HourlyRate is decimal rate && (rate <= 0 || rate != decimal.Truncate(rate) || rate > 9_999_999_999m))
            ModelState.AddModelError(nameof(model.HourlyRate), "Giá phải là số nguyên VND lớn hơn 0 và không vượt quá 9.999.999.999.");

    }

    private static bool IsNumberConflict(Exception exception) =>
        exception is Microsoft.Data.SqlClient.SqlException { Number: 1205 or 2601 or 2627 } ||
        exception is DbUpdateException { InnerException: Microsoft.Data.SqlClient.SqlException { Number: 1205 or 2601 or 2627 } };

    private async Task ValidateNumberAsync(AdminCourtFormViewModel model, Court? current, CancellationToken ct)
    {
        if (model.CourtNumber is null or < 1 || model.SportId < 1) return;
        if (current is not null && current.SportId == model.SportId && current.FootballTeamSize == model.FootballTeamSize && current.CourtNumber == model.CourtNumber)
            return;

        var group = db.Courts.Where(c => c.SportId == model.SportId && c.FootballTeamSize == model.FootballTeamSize);
        var currentId = current?.Id;
        if (await group.AnyAsync(c => c.CourtNumber == model.CourtNumber && c.Id != currentId, ct))
        {
            ModelState.AddModelError(nameof(model.CourtNumber), $"Sân số {model.CourtNumber} đã tồn tại trong nhóm sân này. Vui lòng chọn số sân khác.");
            return;
        }

        if (current is not null && ((current.SportId == model.SportId && current.FootballTeamSize == model.FootballTeamSize) ||
            await db.Courts.AnyAsync(c => c.SportId == current.SportId && c.FootballTeamSize == current.FootballTeamSize && c.CourtNumber > current.CourtNumber, ct)))
        {
            ModelState.AddModelError(nameof(model.CourtNumber), "Không thể đổi số hoặc chuyển môn nếu làm thiếu số sân trong dãy hiện tại.");
            return;
        }

        var maxNumber = await group
            .MaxAsync(c => (int?)c.CourtNumber, ct) ?? 0;
        if (maxNumber == int.MaxValue)
            ModelState.AddModelError(nameof(model.CourtNumber), "Nhóm sân này đã đạt giới hạn số sân có thể quản lý.");
        else if (model.CourtNumber != maxNumber + 1)
            ModelState.AddModelError(nameof(model.CourtNumber), maxNumber == 0
                ? "Nhóm sân này chưa có sân nào. Vui lòng tạo Sân số 1 trước khi thêm các sân tiếp theo."
                : $"Chưa thể tạo Sân số {model.CourtNumber} vì các số sân nhỏ hơn chưa được tạo đầy đủ. Vui lòng tạo Sân số {maxNumber + 1} trước.");
    }

    private async Task PopulateSportsAsync(AdminCourtFormViewModel model, CancellationToken cancellationToken)
    {
        var sports = await db.Sports.AsNoTracking().OrderBy(s => s.Id)
            .ToListAsync(cancellationToken);
        model.Sports = sports.Select(s => new SelectListItem(s.Name, s.Id.ToString())).ToList();
        model.FootballSportId = sports.Where(s => s.Code == "football").Select(s => (int?)s.Id).SingleOrDefault();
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
