using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using SportCourt.Web.Data;

namespace SportCourt.Web.Services.Payments;

public sealed class VnpayQueryDr(HttpClient http, IMemoryCache cache, IConfiguration configuration,
    ILogger<VnpayQueryDr> logger)
{
    private static readonly TimeZoneInfo Vietnam = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
    private static readonly string[] ResponseFields = [
        "vnp_ResponseId", "vnp_Command", "vnp_ResponseCode", "vnp_Message", "vnp_TmnCode",
        "vnp_TxnRef", "vnp_Amount", "vnp_BankCode", "vnp_PayDate", "vnp_TransactionNo",
        "vnp_TransactionType", "vnp_TransactionStatus", "vnp_OrderInfo", "vnp_PromotionCode",
        "vnp_PromotionAmount"
    ];

    public async Task<bool> ReconcileAsync(SportCourtDbContext db, int bookingId,
        CancellationToken cancellationToken)
    {
        var tmnCode = configuration["Vnpay:TmnCode"];
        var secret = configuration["Vnpay:HashSecret"];
        var queryIpAddress = configuration["Vnpay:QueryIpAddress"];
        if (string.IsNullOrWhiteSpace(tmnCode) || string.IsNullOrWhiteSpace(secret) ||
            !IPAddress.TryParse(queryIpAddress, out var serverIp) ||
            IPAddress.IsLoopback(serverIp) || serverIp.Equals(IPAddress.Any) ||
            serverIp.Equals(IPAddress.IPv6Any))
        {
            logger.LogWarning("VNPay QueryDR is missing a valid server IP address");
            return false;
        }

        var attempt = await db.VnpayPaymentAttempts.AsNoTracking()
            .Where(x => x.BookingId == bookingId && (x.Status == "pending" || x.Status == "expired"))
            .OrderByDescending(x => x.CreatedAt).FirstOrDefaultAsync(cancellationToken);
        if (attempt is null || DateTimeOffset.UtcNow - attempt.CreatedAt < TimeSpan.FromSeconds(30))
            return false;

        var cacheKey = "vnpay-querydr:" + attempt.TxnRef;
        if (cache.TryGetValue(cacheKey, out _)) return false;
        cache.Set(cacheKey, true, TimeSpan.FromMinutes(5));

        var now = DateTimeOffset.UtcNow;
        var fields = new Dictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_RequestId"] = Guid.NewGuid().ToString("N"),
            ["vnp_Version"] = "2.1.0",
            ["vnp_Command"] = "querydr",
            ["vnp_TmnCode"] = tmnCode,
            ["vnp_TxnRef"] = attempt.TxnRef,
            ["vnp_TransactionDate"] = GatewayTime(attempt.CreatedAt),
            ["vnp_CreateDate"] = GatewayTime(now),
            ["vnp_IpAddr"] = serverIp.ToString(),
            ["vnp_OrderInfo"] = "Kiem tra coc san " + attempt.TxnRef
        };
        var requestData = string.Join("|", new[] { "vnp_RequestId", "vnp_Version", "vnp_Command",
            "vnp_TmnCode", "vnp_TxnRef", "vnp_TransactionDate", "vnp_CreateDate", "vnp_IpAddr",
            "vnp_OrderInfo" }.Select(key => fields[key]));
        fields["vnp_SecureHash"] = Sign(requestData, secret);

        try
        {
            using var response = await http.PostAsJsonAsync(
                "https://sandbox.vnpayment.vn/merchant_webapi/api/transaction", fields, cancellationToken);
            response.EnsureSuccessStatusCode();
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var json = await JsonDocument.ParseAsync(stream, cancellationToken: cancellationToken);
            if (json.RootElement.ValueKind != JsonValueKind.Object) return false;
            var result = json.RootElement.EnumerateObject().ToDictionary(x => x.Name,
                x => x.Value.ValueKind == JsonValueKind.String ? x.Value.GetString() ?? "" : x.Value.ToString(),
                StringComparer.Ordinal);

            logger.LogInformation("VNPay QueryDR response code {ResponseCode}, transaction status {TransactionStatus}",
                result.GetValueOrDefault("vnp_ResponseCode"),
                result.GetValueOrDefault("vnp_TransactionStatus"));

            if (!Verify(result, secret) ||
                (result.TryGetValue("vnp_Command", out var command) &&
                    !string.IsNullOrEmpty(command) && command != "querydr") ||
                result.GetValueOrDefault("vnp_TmnCode") != tmnCode ||
                result.GetValueOrDefault("vnp_TxnRef") != attempt.TxnRef ||
                result.GetValueOrDefault("vnp_ResponseCode") != "00" ||
                result.GetValueOrDefault("vnp_TransactionType") != "01" ||
                result.GetValueOrDefault("vnp_TransactionStatus") != "00" ||
                !long.TryParse(result.GetValueOrDefault("vnp_Amount"), NumberStyles.None,
                    CultureInfo.InvariantCulture, out var amount) || amount != attempt.Amount * 100m ||
                string.IsNullOrWhiteSpace(result.GetValueOrDefault("vnp_TransactionNo"))) return false;

            return (await VnpayIpnProcessor.ProcessVerifiedAsync(db, result, tmnCode,
                DateTimeOffset.UtcNow, cancellationToken)).RspCode == "00";
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException &&
            !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("VNPay QueryDR request failed: {ErrorType}", ex.GetType().Name);
            return false;
        }
    }

    private static string GatewayTime(DateTimeOffset value) => TimeZoneInfo.ConvertTime(value, Vietnam)
        .ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture);

    private static string Sign(string value, string secret) => Convert.ToHexStringLower(
        HMACSHA512.HashData(Encoding.UTF8.GetBytes(secret), Encoding.UTF8.GetBytes(value)));

    private static bool Verify(IReadOnlyDictionary<string, string> fields, string secret)
    {
        if (string.IsNullOrWhiteSpace(fields.GetValueOrDefault("vnp_ResponseId")) ||
            !fields.TryGetValue("vnp_SecureHash", out var hash) || hash.Length != 128) return false;
        byte[] actual;
        try { actual = Convert.FromHexString(hash); }
        catch (FormatException) { return false; }
        var data = string.Join("|", ResponseFields.Select(key => fields.GetValueOrDefault(key) ?? ""));
        var expected = Convert.FromHexString(Sign(data, secret));
        return CryptographicOperations.FixedTimeEquals(expected, actual);
    }
}
