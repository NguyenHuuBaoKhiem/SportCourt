using System.Data;
using System.Globalization;
using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;

namespace SportCourt.Web.Services.Payments;

public sealed record VnpayIpnResult(
    [property: JsonPropertyName("RspCode")] string RspCode,
    [property: JsonPropertyName("Message")] string Message);

public static class VnpayIpnProcessor
{
    public static async Task<VnpayIpnResult> ProcessAsync(
        SportCourtDbContext db,
        IReadOnlyDictionary<string, string> fields,
        string tmnCode,
        string hashSecret,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {
        if (!VnpaySignature.Verify(fields, hashSecret))
        {
            return new("97", "Invalid signature");
        }

        return await ProcessVerifiedAsync(db, fields, tmnCode, now, cancellationToken);
    }

    // Only call after authenticating a VNPay response with its own protocol signature.
    internal static async Task<VnpayIpnResult> ProcessVerifiedAsync(
        SportCourtDbContext db,
        IReadOnlyDictionary<string, string> fields,
        string tmnCode,
        DateTimeOffset now,
        CancellationToken cancellationToken = default)
    {

        if (!fields.TryGetValue("vnp_TmnCode", out var incomingTmn) || incomingTmn != tmnCode ||
            !fields.TryGetValue("vnp_TxnRef", out var txnRef) || string.IsNullOrWhiteSpace(txnRef))
        {
            return new("01", "Order not found");
        }

        await using var transaction = await db.Database.BeginTransactionAsync(
            IsolationLevel.Serializable, cancellationToken);
        var attempt = await db.VnpayPaymentAttempts.SingleOrDefaultAsync(x => x.TxnRef == txnRef,
            cancellationToken);
        if (attempt is null)
        {
            return new("01", "Order not found");
        }

        if (!fields.TryGetValue("vnp_Amount", out var rawAmount) ||
            !long.TryParse(rawAmount, NumberStyles.None, CultureInfo.InvariantCulture, out var amountInCents) ||
            amountInCents != attempt.Amount * 100m)
        {
            return new("04", "Invalid amount");
        }

        if (attempt.Status is not ("pending" or "expired"))
        {
            return new("02", "Already processed");
        }

        if (!fields.TryGetValue("vnp_ResponseCode", out var responseCode) ||
            !fields.TryGetValue("vnp_TransactionStatus", out var transactionStatus) ||
            !fields.TryGetValue("vnp_TransactionNo", out var transactionNo) ||
            string.IsNullOrWhiteSpace(transactionNo))
        {
            return new("99", "Incomplete result");
        }

        var booking = await db.Bookings.SingleOrDefaultAsync(x => x.Id == attempt.BookingId,
            cancellationToken);
        if (booking is null)
        {
            return new("01", "Order not found");
        }

        var success = responseCode == "00" && transactionStatus == "00";
        attempt.Status = success ? "succeeded" : "failed";
        attempt.ResponseCode = responseCode;
        attempt.GatewayTransactionNo = transactionNo;
        attempt.CompletedAt = now;

        if (success)
        {
            var payment = new Payment
            {
                BookingId = booking.Id,
                Amount = attempt.Amount,
                Method = "vnpay",
                PaidAt = now,
                Note = booking.Status == "cancelled" || now >= attempt.ExpiresAt
                    ? "Cọc đến muộn, cần xử lý" : null
            };
            db.Payments.Add(payment);
            await db.SaveChangesAsync(cancellationToken);
            attempt.PaymentId = payment.Id;

            if (booking.Status == "pending" && now < attempt.ExpiresAt)
            {
                booking.Status = "confirmed";
            }
            else if (booking.Status == "pending")
            {
                booking.Status = "cancelled";
            }
        }
        else if (booking.Status == "pending")
        {
            booking.Status = "cancelled";
        }

        await db.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);
        return new("00", "Confirm Success");
    }
}
