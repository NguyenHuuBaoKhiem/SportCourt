namespace SportCourt.Web.Models;

public class Sport
{
    public int Id { get; set; }
    public string Code { get; set; } = "";
    public string Name { get; set; } = "";
}

public class Court
{
    public int Id { get; set; }
    public int SportId { get; set; }
    public int? FootballTeamSize { get; set; }
    public int CourtNumber { get; set; }
    public string Name { get; set; } = "";
    public string Location { get; set; } = "";
    public string? Description { get; set; }
    public string? ImageUrl { get; set; }
    public decimal HourlyRate { get; set; }
    public string Status { get; set; } = "active";
    public DateTimeOffset CreatedAt { get; set; }
}

public class Customer
{
    public int Id { get; set; }
    public string FullName { get; set; } = "";
    public string Phone { get; set; } = "";
    public string? Email { get; set; }
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class StaffUser
{
    public int Id { get; set; }
    public string UserName { get; set; } = "";
    public string PasswordHash { get; set; } = "";
    public string DisplayName { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAt { get; set; }
}

public class Booking
{
    public int Id { get; set; }
    public string BookingCode { get; set; } = "";
    public int CourtId { get; set; }
    public int CustomerId { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public decimal TotalAmount { get; set; }
    public string Status { get; set; } = "pending";
    public string? Notes { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public class Payment
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public decimal Amount { get; set; }
    public string Method { get; set; } = "";
    public DateTimeOffset PaidAt { get; set; }
    public string? Note { get; set; }
}

public class CourtBlock
{
    public int Id { get; set; }
    public int CourtId { get; set; }
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public string? Reason { get; set; }
}

public class CourtOpeningHour
{
    public int Id { get; set; }
    public int CourtId { get; set; }
    public byte DayOfWeek { get; set; }
    public TimeOnly OpensAt { get; set; }
    public TimeOnly ClosesAt { get; set; }
}

public class CourtImage
{
    public int Id { get; set; }
    public int CourtId { get; set; }
    public string ImageUrl { get; set; } = "";
    public string? AltText { get; set; }
    public int SortOrder { get; set; }
}

public class VnpayPaymentAttempt
{
    public int Id { get; set; }
    public int BookingId { get; set; }
    public int? PaymentId { get; set; }
    public string TxnRef { get; set; } = "";
    public decimal Amount { get; set; }
    public string Status { get; set; } = "pending";
    public string? GatewayTransactionNo { get; set; }
    public string? ResponseCode { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset ExpiresAt { get; set; }
    public DateTimeOffset? CompletedAt { get; set; }
}
