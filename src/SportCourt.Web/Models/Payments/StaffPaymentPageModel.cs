using SportCourt.Web.Services.Payments;

namespace SportCourt.Web.Models.Payments;

public sealed class StaffPaymentPageModel
{
    public int BookingId { get; init; }
    public PaymentSummary Summary { get; init; } = null!;
    public decimal Amount { get; init; }
    public string Method { get; init; } = "cash";
    public string? Message { get; init; }
    public bool Success { get; init; }
}

public sealed class RemainingPaymentInput
{
    public int BookingId { get; set; }
    public decimal Amount { get; set; }
    public string Method { get; set; } = "";
}
