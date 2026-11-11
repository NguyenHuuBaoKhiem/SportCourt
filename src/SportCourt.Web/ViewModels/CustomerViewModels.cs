using System.ComponentModel.DataAnnotations;

namespace SportCourt.Web.ViewModels;

public sealed record CustomersIndexViewModel(string Search, IReadOnlyList<CustomerListItem> Customers);

public sealed record CustomerListItem(int Id, string FullName, string Phone, string? Email);

public sealed record CustomerDetailsViewModel(int Id, string FullName, string Phone, string? Email,
    string? Notes, IReadOnlyList<CustomerBookingHistoryItem> Bookings);

public sealed record CustomerBookingHistoryItem(string BookingCode, string CourtName, DateTimeOffset StartsAt,
    DateTimeOffset EndsAt, string Status, decimal TotalAmount);

public sealed record CustomerEditViewModel(int Id, string Phone, CustomerEditInput Input);

public sealed class CustomerEditInput
{
    [Display(Name = "Họ tên")]
    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [StringLength(120, ErrorMessage = "Họ tên tối đa 120 ký tự.")]
    public string FullName { get; set; } = "";

    [Display(Name = "Email")]
    [StringLength(255, ErrorMessage = "Email tối đa 255 ký tự.")]
    [EmailAddress(ErrorMessage = "Email không đúng định dạng.")]
    public string? Email { get; set; }

    [Display(Name = "Ghi chú")]
    public string? Notes { get; set; }
}
