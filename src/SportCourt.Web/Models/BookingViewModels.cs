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
    [Range(6, 21, ErrorMessage = "Giờ bắt đầu phải từ 06:00 đến 21:00.")]
    public int StartHour { get; set; } = 6;
    [Range(7, 22, ErrorMessage = "Giờ kết thúc phải từ 07:00 đến 22:00.")]
    public int EndHour { get; set; } = 7;
    [Required(ErrorMessage = "Vui lòng nhập họ tên.")]
    [StringLength(120, MinimumLength = 2, ErrorMessage = "Họ tên cần từ 2 đến 120 ký tự.")]
    [RegularExpression(@"^[\p{L}][\p{L}\p{M} .'-]*$", ErrorMessage = "Họ tên chỉ được gồm chữ cái, dấu cách, dấu chấm, dấu nháy hoặc dấu gạch nối.")]
    public string FullName { get; set; } = "";
    [Required(ErrorMessage = "Vui lòng nhập số điện thoại.")]
    [RegularExpression(@"^(?:0[35789][0-9]{8}|02[0-9]{8,9})$", ErrorMessage = "Số điện thoại Việt Nam phải có 10–11 chữ số và đúng đầu số.")]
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
    public DateTimeOffset ExpiresAt => CreatedAt.AddMinutes(15);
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
