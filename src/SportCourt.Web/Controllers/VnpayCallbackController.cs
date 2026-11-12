using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models.Payments;
using SportCourt.Web.Services.Payments;

namespace SportCourt.Web.Controllers;

public sealed class VnpayCallbackController(SportCourtDbContext db, IConfiguration configuration) : Controller
{
    [HttpGet("/Payments/VnpayIpn")]
    public async Task<IActionResult> Ipn(CancellationToken cancellationToken)
    {
        var fields = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var entry in Request.Query)
        {
            if (entry.Value.Count != 1)
            {
                return Json(new VnpayIpnResult("99", "Invalid parameters"));
            }

            fields[entry.Key] = entry.Value.ToString();
        }

        var tmnCode = configuration["Vnpay:TmnCode"];
        var hashSecret = configuration["Vnpay:HashSecret"];
        if (string.IsNullOrWhiteSpace(tmnCode) || string.IsNullOrWhiteSpace(hashSecret))
        {
            return Json(new VnpayIpnResult("99", "Merchant not configured"));
        }

        try
        {
            var result = await VnpayIpnProcessor.ProcessAsync(db, fields, tmnCode,
                hashSecret, DateTimeOffset.UtcNow, cancellationToken);
            return Json(result);
        }
        catch (Exception) when (!cancellationToken.IsCancellationRequested)
        {
            return Json(new VnpayIpnResult("99", "System error"));
        }
    }

    [HttpGet("/Payments/VnpayReturn")]
    public async Task<IActionResult> Return([FromQuery(Name = "vnp_TxnRef")] string? txnRef,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(txnRef))
        {
            return View(new VnpayReturnPageModel("unknown", "Không tìm thấy giao dịch."));
        }

        var status = await db.VnpayPaymentAttempts.AsNoTracking()
            .Where(x => x.TxnRef == txnRef)
            .Select(x => x.Status)
            .SingleOrDefaultAsync(cancellationToken);
        var message = status switch
        {
            "succeeded" => "Đã ghi nhận tiền cọc. Vui lòng tra cứu đơn để xem trạng thái đặt sân.",
            "failed" => "Thanh toán không thành công. Bạn có thể tra cứu đơn để kiểm tra lại.",
            "expired" => "Giao dịch đã hết hạn. Vui lòng tra cứu đơn để xem trạng thái hiện tại.",
            "pending" => "Đang chờ xác nhận từ VNPay. Vui lòng tra cứu lại sau ít phút.",
            _ => "Không tìm thấy giao dịch."
        };
        return View(new VnpayReturnPageModel(status ?? "unknown", message));
    }
}
