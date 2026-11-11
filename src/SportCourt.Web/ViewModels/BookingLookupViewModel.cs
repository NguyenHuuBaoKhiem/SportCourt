using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using SportCourt.Web.Services.Payments;

namespace SportCourt.Web.ViewModels;

public sealed class BookingLookupViewModel
{
    [Display(Name = "Mã đặt sân")]
    [Required(ErrorMessage = "Vui lòng nhập mã đặt sân.")]
    public string BookingCode { get; set; } = "";

    [Display(Name = "Số điện thoại")]
    [Required(ErrorMessage = "Vui lòng nhập số điện thoại.")]
    public string Phone { get; set; } = "";

    [BindNever]
    public bool NotFound { get; set; }

    [BindNever]
    public BookingLookupResult? Result { get; set; }
}

public sealed record BookingLookupResult(
    string CourtName,
    string SportName,
    DateTimeOffset StartsAt,
    DateTimeOffset EndsAt,
    string Status,
    PaymentSummary Payment,
    string? DepositPhone);
