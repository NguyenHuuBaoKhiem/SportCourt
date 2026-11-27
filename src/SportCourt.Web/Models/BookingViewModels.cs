using System.ComponentModel.DataAnnotations;

namespace SportCourt.Web.Models;

public class BookingCreateViewModel
{
    public int CourtId { get; set; }
    public string CourtName { get; set; } = "";
    public decimal HourlyRate { get; set; }
    [Required(ErrorMessage = "Vui lòng chọn ngày.")]
    [DataType(DataType.Date)]
    public DateOnly Date { get; set; }
    [Range(6, 21)]
    public int StartHour { get; set; } = 6;
    [Range(7, 22)]
    public int EndHour { get; set; } = 7;
    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [StringLength(120)]
    public string FullName { get; set; } = "";
    [Required(ErrorMessage = "Vui lòng nhập số điện thoại.")]
    [StringLength(20)]
    public string Phone { get; set; } = "";
    public string? Notes { get; set; }
    public decimal QuotedHourlyRate { get; set; }
    public List<BookingSlotViewModel> Slots { get; set; } = [];
}

public record BookingSlotViewModel(int Hour, bool Available);

public class BookingSummaryViewModel
{
    public int Id { get; set; }
    public string BookingCode { get; set; } = "";
    public string CourtName { get; set; } = "";
    public string CustomerName { get; set; } = "";
    public string Phone { get; set; } = "";
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
    public string Status { get; set; } = "";
    public bool HasPendingAttempt { get; set; }
    public decimal Deposit => Math.Ceiling(TotalAmount * 0.30m);
    public DateTimeOffset ExpiresAt => CreatedAt.Add(Services.Payments.PaymentRules.CustomerPaymentDuration);
}

public class AdminBookingsIndexViewModel
{
    [DataType(DataType.Date)]
    public DateOnly? Date { get; set; }
    public int? CourtId { get; set; }
    public string? Status { get; set; }
    public List<Court> Courts { get; set; } = [];
    public List<BookingSummaryViewModel> Bookings { get; set; } = [];
}
