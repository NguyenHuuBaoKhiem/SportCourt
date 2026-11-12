using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.Services;

var checks = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception($"FAILED: {name}");
    checks++;
    Console.WriteLine($"PASS: {name}");
}

var date = new DateOnly(2026, 11, 8);
var first = BookingService.AtVietnamTime(date, 6);
var last = BookingService.AtVietnamTime(date, 22);
Check(first.Offset == TimeSpan.Zero && first.Hour == 23 && first.Day == 7, "06:00 Vietnam maps to previous UTC day");
Check(last.Offset == TimeSpan.Zero && last.Hour == 15 && last.Day == 8, "22:00 Vietnam maps to 15:00 UTC");
Check(last - first == TimeSpan.FromHours(16), "fixed schedule contains 16 one-hour slots");
Check(BookingService.AtVietnamTime(date, 19) == BookingService.AtVietnamTime(date, 18).AddHours(1), "adjacent slots share a boundary");
Check(BookingService.NormalizePhone(" 0912-345 678 ") == "0912345678", "phone punctuation is removed");
Check(BookingService.IsValidCustomerName("Nguyễn Văn An"), "Vietnamese customer name is accepted");
Check(!BookingService.IsValidCustomerName("A1") && !BookingService.IsValidCustomerName("A"), "short or numeric customer name is rejected");
Check(BookingService.IsValidVietnamPhone("0912345678") && BookingService.IsValidVietnamPhone("02812345678"), "Vietnamese mobile and landline are accepted");
Check(!BookingService.IsValidVietnamPhone("12345") && !BookingService.IsValidVietnamPhone("0912-345-678"), "invalid booking phone is rejected");
Check(BookingService.CalculateTotalAmount(200000m, 2) == 400000m, "valid multi-hour total is calculated");
Check(BookingService.CalculateTotalAmount(9_999_999_999m, 2) is null, "total exceeding SQL decimal precision is rejected");
Check(BookingService.CalculateTotalAmount(9_999_999_999m, 1) == 9_999_999_999m, "maximum one-hour total remains valid");
Check(new BookingSummaryViewModel { TotalAmount = 100001m }.Deposit == 30001m, "30 percent deposit rounds up to whole VND");
Check(new BookingSummaryViewModel { TotalAmount = 100000m }.Deposit == 30000m, "exact deposit remains unchanged");
Check(new BookingSummaryViewModel { CreatedAt = first }.ExpiresAt == first.AddMinutes(15), "hold expires after 15 minutes");
// These inputs are rejected before any SQL connection is opened.
var options = new DbContextOptionsBuilder<SportCourtDbContext>()
    .UseSqlServer("Server=127.0.0.1,1;Database=SportCourtManager;Integrated Security=true;TrustServerCertificate=true")
    .Options;
await using var db = new SportCourtDbContext(options);
var service = new BookingService(db);
var future = DateOnly.FromDateTime(BookingService.VietnamNow.DateTime.AddDays(2));
async Task CheckRejected(int startHour, int endHour, DateOnly day, string name, string phone, string label)
{
    var (booking, error) = await service.CreateAsync(new BookingCreateViewModel
    {
        Date = day, StartHour = startHour, EndHour = endHour, FullName = name, Phone = phone
    }, CancellationToken.None);
    Check(booking is null && error is not null, label);
}
await CheckRejected(22, 23, future, "Khách", "0912345678", "22:00-23:00 is rejected");
await CheckRejected(18, 18, future, "Khách", "0912345678", "empty time range is rejected");
await CheckRejected(20, 19, future, "Khách", "0912345678", "reversed time range is rejected");
await CheckRejected(6, 7, future.AddDays(-10), "Khách", "0912345678", "past date is rejected");
await CheckRejected(6, 7, future, "   ", "0912345678", "blank customer name is rejected");
await CheckRejected(6, 7, future, "Khách", "123", "invalid phone is rejected");
Console.WriteLine($"{checks} booking checks passed.");
