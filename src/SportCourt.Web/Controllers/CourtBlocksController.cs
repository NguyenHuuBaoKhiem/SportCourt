using System.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.ViewModels;

namespace SportCourt.Web.Controllers;

[Authorize]
public class CourtBlocksController(SportCourtDbContext db) : Controller
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);

    public async Task<IActionResult> Index(CancellationToken cancellationToken)
    {
        var blocks = await (
            from block in db.CourtBlocks.AsNoTracking()
            join court in db.Courts.AsNoTracking() on block.CourtId equals court.Id
            join sport in db.Sports on court.SportId equals sport.Id
            orderby block.StartsAt descending, block.Id descending
            select new CourtBlockListItemViewModel
            {
                Id = block.Id,
                CourtName = sport.Name + (court.FootballTeamSize.HasValue ? " " + court.FootballTeamSize + " người" : "") + " - Sân số " + court.CourtNumber,
                StartsAt = block.StartsAt,
                EndsAt = block.EndsAt,
                Reason = block.Reason
            }).ToListAsync(cancellationToken);

        return View(blocks);
    }

    [HttpGet]
    public async Task<IActionResult> Create(CancellationToken cancellationToken)
    {
        var model = new CourtBlockFormViewModel();
        await PopulateCourtsAsync(model, cancellationToken);
        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CourtBlockFormViewModel model, CancellationToken cancellationToken)
    {
        if (model.Date == default)
            ModelState.AddModelError(nameof(model.Date), "Vui lòng chọn ngày hợp lệ.");
        if (model.StartHour >= model.EndHour)
            ModelState.AddModelError(nameof(model.EndHour), "Giờ kết thúc phải sau giờ bắt đầu.");
        if (string.IsNullOrWhiteSpace(model.Reason))
            ModelState.AddModelError(nameof(model.Reason), "Vui lòng nhập lý do khóa.");

        if (!ModelState.IsValid)
            return await InvalidCreateAsync(model, cancellationToken);

        // Việt Nam dùng UTC+07:00 quanh năm; lưu thời điểm UTC theo kiểu DateTimeOffset.
        var startsAt = new DateTimeOffset(model.Date.Year, model.Date.Month, model.Date.Day,
            model.StartHour, 0, 0, VietnamOffset).ToUniversalTime();
        var endsAt = new DateTimeOffset(model.Date.Year, model.Date.Month, model.Date.Day,
            model.EndHour, 0, 0, VietnamOffset).ToUniversalTime();

        try
        {
            await using (var transaction = await db.Database.BeginTransactionAsync(
                IsolationLevel.Serializable, cancellationToken))
            {
                if (!await db.Courts.AnyAsync(c => c.Id == model.CourtId, cancellationToken))
                {
                    ModelState.AddModelError(nameof(model.CourtId), "Sân không tồn tại.");
                }
                else if (await db.Bookings.AsNoTracking().AnyAsync(b =>
                    b.CourtId == model.CourtId && b.Status != "cancelled" &&
                    b.StartsAt < endsAt && b.EndsAt > startsAt, cancellationToken))
                {
                    ModelState.AddModelError(string.Empty, "Khung giờ này đã có đơn đặt sân chưa hủy.");
                }
                else if (await db.CourtBlocks.AsNoTracking().AnyAsync(b =>
                    b.CourtId == model.CourtId &&
                    b.StartsAt < endsAt && b.EndsAt > startsAt, cancellationToken))
                {
                    ModelState.AddModelError(string.Empty, "Khung giờ này đã bị khóa.");
                }
                else
                {
                    db.CourtBlocks.Add(new CourtBlock
                    {
                        CourtId = model.CourtId,
                        StartsAt = startsAt,
                        EndsAt = endsAt,
                        Reason = model.Reason.Trim()
                    });
                    await db.SaveChangesAsync(cancellationToken);
                    await transaction.CommitAsync(cancellationToken);
                }
            }
        }
        catch (Exception ex) when (IsDeadlock(ex))
        {
            ModelState.AddModelError(string.Empty,
                "Khung giờ vừa được thao tác đồng thời. Vui lòng kiểm tra lại và thử lần nữa.");
        }

        // Transaction đã commit hoặc rollback và được giải phóng trước khi truy vấn lại danh sách sân.
        if (!ModelState.IsValid)
            return await InvalidCreateAsync(model, cancellationToken);

        TempData["Success"] = "Đã khóa giờ sân.";
        return RedirectToAction(nameof(Index));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
    {
        var block = await db.CourtBlocks.FirstOrDefaultAsync(b => b.Id == id, cancellationToken);
        if (block is null) return NotFound();

        db.CourtBlocks.Remove(block);
        await db.SaveChangesAsync(cancellationToken);
        TempData["Success"] = "Đã bỏ khóa giờ sân.";
        return RedirectToAction(nameof(Index));
    }

    private async Task<IActionResult> InvalidCreateAsync(
        CourtBlockFormViewModel model, CancellationToken cancellationToken)
    {
        await PopulateCourtsAsync(model, cancellationToken);
        return View(nameof(Create), model);
    }

    private async Task PopulateCourtsAsync(CourtBlockFormViewModel model, CancellationToken cancellationToken)
    {
        model.Courts = await db.Courts.AsNoTracking()
            .Join(db.Sports, c => c.SportId, s => s.Id, (c, s) => new { Court = c, Sport = s })
            .OrderBy(item => item.Sport.Id).ThenBy(item => item.Court.CourtNumber)
            .Select(item => new SelectListItem(item.Sport.Name + (item.Court.FootballTeamSize.HasValue ? " " + item.Court.FootballTeamSize + " người" : "") + " - Sân số " + item.Court.CourtNumber, item.Court.Id.ToString()))
            .ToListAsync(cancellationToken);
    }

    private static bool IsDeadlock(Exception exception) =>
        exception.GetBaseException() is SqlException { Number: 1205 };
}
