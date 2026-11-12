using System.Net;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models.Payments;
using SportCourt.Web.Services.Payments;

namespace SportCourt.Web.Controllers;

[Route("Payments")]
public sealed class DepositController(SportCourtDbContext db, IConfiguration configuration,
    VnpayQueryDr queryDr) : Controller
{
    [HttpGet("")]
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Index([FromQuery] int? bookingId,
        CancellationToken cancellationToken)
    {
        if (bookingId is null) return View(new DepositPageModel());
        if (User.Identity?.IsAuthenticated != true) return Challenge();

        var summary = await PaymentSummaryReader.GetAsync(db, bookingId.Value,
            DateTimeOffset.UtcNow, cancellationToken);
        if (summary is null) return NotFound();
        var successMessage = TempData["RecordRemainingSuccess"] as string;

        return View("Staff", new StaffPaymentPageModel
        {
            BookingId = bookingId.Value,
            Summary = summary,
            Amount = summary.RemainingAmount,
            Message = successMessage,
            Success = successMessage is not null
        });
    }

    [HttpPost("RecordRemaining")]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordRemaining(RemainingPaymentInput input,
        CancellationToken cancellationToken)
    {
        var result = await RemainingPaymentService.RecordAsync(db, input.BookingId,
            input.Amount, input.Method, DateTimeOffset.UtcNow, cancellationToken);
        if (result.Status == RemainingPaymentStatus.Recorded)
        {
            TempData["RecordRemainingSuccess"] = "Đã ghi nhận khoản thanh toán.";
            return RedirectToAction(nameof(Index), new { bookingId = input.BookingId });
        }

        var summary = await PaymentSummaryReader.GetAsync(db, input.BookingId,
            DateTimeOffset.UtcNow, cancellationToken);
        if (summary is null) return NotFound();

        var message = result.Status switch
        {
            RemainingPaymentStatus.BookingNotConfirmed => "Chỉ đơn đã xác nhận mới được ghi tiền còn lại.",
            RemainingPaymentStatus.AlreadyPaid => "Đơn này đã thu đủ tiền.",
            RemainingPaymentStatus.InvalidMethod => "Chỉ nhận tiền mặt hoặc chuyển khoản.",
            _ => "Số tiền phải là số nguyên VND lớn hơn 0 và không vượt số còn lại."
        };
        return View("Staff", new StaffPaymentPageModel
        {
            BookingId = input.BookingId,
            Summary = summary,
            Amount = input.Amount,
            Method = input.Method,
            Message = message
        });
    }

    [HttpPost("Lookup")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Lookup(DepositPageModel input, CancellationToken cancellationToken)
    {
        var page = new DepositPageModel
        {
            BookingCode = input.BookingCode?.Trim() ?? "",
            Phone = input.Phone?.Trim() ?? ""
        };
        var bookingId = await FindBookingIdAsync(page.BookingCode, page.Phone, cancellationToken);
        if (bookingId is null)
        {
            page.Message = "Không tìm thấy đơn với mã và số điện thoại đã nhập.";
            return View("Index", page);
        }

        await queryDr.ReconcileAsync(db, bookingId.Value, cancellationToken);
        page.Summary = await PaymentSummaryReader.GetAsync(db, bookingId.Value,
            DateTimeOffset.UtcNow, cancellationToken);
        return View("Index", page);
    }

    [HttpPost("Start")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Start(DepositPageModel input, CancellationToken cancellationToken)
    {
        var page = new DepositPageModel
        {
            BookingCode = input.BookingCode?.Trim() ?? "",
            Phone = input.Phone?.Trim() ?? ""
        };
        var bookingId = await FindBookingIdAsync(page.BookingCode, page.Phone, cancellationToken);
        if (bookingId is null)
        {
            page.Message = "Không tìm thấy đơn với mã và số điện thoại đã nhập.";
            return View("Index", page);
        }

        var tmnCode = configuration["Vnpay:TmnCode"];
        var hashSecret = configuration["Vnpay:HashSecret"];
        var returnUrl = configuration["Vnpay:ReturnUrl"];
        if (string.IsNullOrWhiteSpace(tmnCode) || string.IsNullOrWhiteSpace(hashSecret) ||
            string.IsNullOrWhiteSpace(returnUrl))
        {
            page.Message = "Thanh toán VNPay chưa được cấu hình. Vui lòng liên hệ nhân viên.";
            page.Summary = await PaymentSummaryReader.GetAsync(db, bookingId.Value,
                DateTimeOffset.UtcNow, cancellationToken);
            return View("Index", page);
        }

        var remoteIp = HttpContext.Connection.RemoteIpAddress;
        var ip = remoteIp is null || IPAddress.IsLoopback(remoteIp)
            ? "127.0.0.1"
            : remoteIp.MapToIPv4().ToString();
        DepositStartResult result;
        try
        {
            result = await VnpayDepositStarter.StartAsync(db, bookingId.Value,
                new VnpaySandboxSettings(tmnCode, hashSecret, returnUrl), ip,
                DateTimeOffset.UtcNow, cancellationToken);
        }
        catch (ArgumentException)
        {
            page.Message = "Cấu hình VNPay chưa hợp lệ. Vui lòng liên hệ nhân viên.";
            return View("Index", page);
        }

        if (result.Status == DepositStartStatus.Created && result.PaymentUrl is not null)
        {
            return Redirect(result.PaymentUrl);
        }

        page.Message = result.Status switch
        {
            DepositStartStatus.AttemptInProgress => "Đơn đang có một lượt thanh toán chờ xử lý. Vui lòng kiểm tra lại sau.",
            DepositStartStatus.AlreadyPaid => "Đơn đã có khoản thanh toán.",
            _ => "Đơn không còn đủ điều kiện đặt cọc. Vui lòng tra cứu lại."
        };
        page.Summary = await PaymentSummaryReader.GetAsync(db, bookingId.Value,
            DateTimeOffset.UtcNow, cancellationToken);
        return View("Index", page);
    }

    private async Task<int?> FindBookingIdAsync(string code, string phone,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(code) || string.IsNullOrWhiteSpace(phone) ||
            code.Length > 30 || phone.Length > 20)
        {
            return null;
        }

        return await (from booking in db.Bookings.AsNoTracking()
            join customer in db.Customers.AsNoTracking() on booking.CustomerId equals customer.Id
            where booking.BookingCode == code && customer.Phone == phone
            select (int?)booking.Id).SingleOrDefaultAsync(cancellationToken);
    }
}
