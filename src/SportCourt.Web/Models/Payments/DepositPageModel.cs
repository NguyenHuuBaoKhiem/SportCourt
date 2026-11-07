using SportCourt.Web.Services.Payments;

namespace SportCourt.Web.Models.Payments;

public sealed class DepositPageModel
{
    public string BookingCode { get; set; } = "";
    public string Phone { get; set; } = "";
    public PaymentSummary? Summary { get; set; }
    public string? Message { get; set; }
}
