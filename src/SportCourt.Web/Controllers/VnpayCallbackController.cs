using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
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
    [ResponseCache(NoStore = true, Location = ResponseCacheLocation.None)]
    public async Task<IActionResult> Return([FromQuery(Name = "vnp_TxnRef")] string? txnRef,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(txnRef))
        {
            return View("Return", model: "Không tìm thấy giao dịch.");
        }

        var status = await db.VnpayPaymentAttempts.AsNoTracking()
            .Where(x => x.TxnRef == txnRef)
            .Select(x => x.Status)
            .SingleOrDefaultAsync(cancellationToken);
        var message = status switch
        {
            "succeeded" => "Đã ghi nhận khoản thanh toán. Tra cứu đơn để xem trạng thái đặt sân.",
            "failed" => "Thanh toán không thành công.",
            "expired" => "Giao dịch đã hết hạn.",
            "pending" => "Đang chờ xác nhận từ VNPay. Vui lòng kiểm tra lại sau.",
            _ => "Không tìm thấy giao dịch."
        };
        return View("Return", model: message);
    }
}
