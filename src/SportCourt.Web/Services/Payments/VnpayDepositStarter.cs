using System.Data;
using System.Globalization;
using System.Net;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;

namespace SportCourt.Web.Services.Payments;

public sealed record VnpaySandboxSettings(string TmnCode, string HashSecret, string ReturnUrl);

public enum DepositStartStatus
{
    Created,
    BookingNotFound,
    BookingUnavailable,
    AlreadyPaid,
    AttemptInProgress
}

public sealed record DepositStartResult(DepositStartStatus Status, string? PaymentUrl = null);

public static class VnpayDepositStarter
{
    private static readonly TimeZoneInfo VietnamTimeZone = TimeZoneInfo.FindSystemTimeZoneById("SE Asia Standard Time");
    private const string SandboxUrl = "https://sandbox.vnpayment.vn/paymentv2/vpcpay.html";

    public static async Task<DepositStartResult> StartAsync(
        SportCourtDbContext db,
        int bookingId,
        VnpaySandboxSettings settings,
        string clientIp,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(db);
        ArgumentNullException.ThrowIfNull(settings);
        ValidateSettings(settings, clientIp);
        // The database column has second precision. Keep the signed payment URL and
        // the persisted timestamp identical for a later QueryDR transaction date.
        now = now.AddTicks(-(now.Ticks % TimeSpan.TicksPerSecond));

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);

        var booking = await db.Bookings.SingleOrDefaultAsync(x => x.Id == bookingId, cancellationToken);
        if (booking is null)
        {
            return new(DepositStartStatus.BookingNotFound);
        }

        var expiresAt = booking.CreatedAt.Add(PaymentRules.BookingHoldDuration);
        var paymentDeadline = booking.CreatedAt.Add(PaymentRules.CustomerPaymentDuration);
        if (booking.Status != "pending" || now >= paymentDeadline || booking.TotalAmount <= 0m ||
            decimal.Truncate(booking.TotalAmount) != booking.TotalAmount)
        {
            return new(DepositStartStatus.BookingUnavailable);
        }

        if (await db.Payments.AnyAsync(x => x.BookingId == bookingId, cancellationToken))
        {
            return new(DepositStartStatus.AlreadyPaid);
        }

        if (await db.VnpayPaymentAttempts.AnyAsync(x => x.BookingId == bookingId &&
            x.Status == "pending" && x.ExpiresAt > now, cancellationToken))
        {
            return new(DepositStartStatus.AttemptInProgress);
        }

        var amount = PaymentRules.CalculateDeposit(booking.TotalAmount);
        if (amount > long.MaxValue / 100m)
        {
            return new(DepositStartStatus.BookingUnavailable);
        }

        var txnRef = Guid.NewGuid().ToString("N");
        var attempt = new VnpayPaymentAttempt
        {
            BookingId = bookingId,
            TxnRef = txnRef,
            Amount = amount,
            Status = "pending",
            CreatedAt = now,
            ExpiresAt = expiresAt
        };
        db.VnpayPaymentAttempts.Add(attempt);
        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return new(DepositStartStatus.Created,
            BuildPaymentUrl(settings, clientIp, booking.BookingCode, txnRef, amount, now, paymentDeadline));
    }

    private static string BuildPaymentUrl(VnpaySandboxSettings settings, string clientIp,
        string bookingCode, string txnRef, decimal amount, DateTimeOffset now, DateTimeOffset expiresAt)
    {
        var fields = new SortedDictionary<string, string>(StringComparer.Ordinal)
        {
            ["vnp_Version"] = "2.1.0",
            ["vnp_Command"] = "pay",
            ["vnp_TmnCode"] = settings.TmnCode,
            ["vnp_Amount"] = (amount * 100m).ToString("0", CultureInfo.InvariantCulture),
            ["vnp_CurrCode"] = "VND",
            ["vnp_TxnRef"] = txnRef,
            ["vnp_OrderInfo"] = $"Dat coc san {bookingCode}",
            ["vnp_OrderType"] = "other",
            ["vnp_Locale"] = "vn",
            ["vnp_ReturnUrl"] = settings.ReturnUrl,
            ["vnp_IpAddr"] = clientIp,
            ["vnp_CreateDate"] = TimeZoneInfo.ConvertTime(now, VietnamTimeZone).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture),
            ["vnp_ExpireDate"] = TimeZoneInfo.ConvertTime(expiresAt, VietnamTimeZone).ToString("yyyyMMddHHmmss", CultureInfo.InvariantCulture)
        };
        var query = string.Join("&", fields.Select(x =>
            $"{WebUtility.UrlEncode(x.Key)}={WebUtility.UrlEncode(x.Value)}"));
        return $"{SandboxUrl}?{query}&vnp_SecureHash={VnpaySignature.Sign(fields, settings.HashSecret)}";
    }

    private static void ValidateSettings(VnpaySandboxSettings settings, string clientIp)
    {
        if (string.IsNullOrWhiteSpace(settings.TmnCode) || string.IsNullOrWhiteSpace(settings.HashSecret) ||
            !Uri.TryCreate(settings.ReturnUrl, UriKind.Absolute, out var returnUrl) ||
            returnUrl.Scheme != Uri.UriSchemeHttps || !IPAddress.TryParse(clientIp, out _))
        {
            throw new ArgumentException("VNPay Sandbox settings or client IP are invalid.");
        }
    }
}
