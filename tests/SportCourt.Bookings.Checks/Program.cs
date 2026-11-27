using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.Services;
using SportCourt.Web.Services.Payments;

var checks = 0;
void Check(bool condition, string name)
{
    if (!condition) throw new Exception($"FAILED: {name}");
    checks++;
    Console.WriteLine($"PASS: {name}");
}

Check(PaymentRules.CustomerPaymentDuration == TimeSpan.FromMinutes(15), "customer payment window remains 15 minutes");
Check(BookingService.IsValidCustomerName("Nguyễn Văn An") && !BookingService.IsValidCustomerName("A1"), "Vietnamese name validation rejects digits");
Check(BookingService.IsValidVietnamPhone("0912345678") && !BookingService.IsValidVietnamPhone("0000000000"), "phone validation checks Vietnamese prefixes");

var date = new DateOnly(2026, 11, 8);
var first = BookingService.AtVietnamTime(date, 6);
var last = BookingService.AtVietnamTime(date, 22);
Check(first.Offset == TimeSpan.Zero && first.Hour == 23 && first.Day == 7, "06:00 Vietnam maps to previous UTC day");
Check(last.Offset == TimeSpan.Zero && last.Hour == 15 && last.Day == 8, "22:00 Vietnam maps to 15:00 UTC");
Check(last - first == TimeSpan.FromHours(16), "fixed schedule contains 16 one-hour slots");
Check(BookingService.AtVietnamTime(date, 19) == BookingService.AtVietnamTime(date, 18).AddHours(1), "adjacent slots share a boundary");
Check(BookingService.NormalizePhone(" 0912-345 678 ") == "0912345678", "phone punctuation is removed");
Check(BookingService.CalculateTotalAmount(200000m, 2) == 400000m, "valid multi-hour total is calculated");
Check(BookingService.CalculateTotalAmount(9_999_999_999m, 2) is null, "total exceeding SQL decimal precision is rejected");
Check(BookingService.CalculateTotalAmount(9_999_999_999m, 1) == 9_999_999_999m, "maximum one-hour total remains valid");
Check(new BookingSummaryViewModel { TotalAmount = 100001m }.Deposit == 30001m, "30 percent deposit rounds up to whole VND");
Check(new BookingSummaryViewModel { TotalAmount = 100000m }.Deposit == 30000m, "exact deposit remains unchanged");
Check(new BookingSummaryViewModel { CreatedAt = first }.ExpiresAt == first.AddMinutes(15), "displayed hold expires after 15 minutes");
Check(SportCourt.Web.Services.Payments.PaymentRules.BookingHoldDuration == TimeSpan.FromMinutes(20), "backend holds bookings for 20 minutes");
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
await CheckRejected(6, 7, future, "Khách", "", "booking without a phone is rejected");
await CheckRejected(6, 7, future, "A1", "0912345678", "numeric customer name is rejected before SQL");
await CheckRejected(6, 7, future, "Khách", "0000000000", "invalid phone prefix is rejected before SQL");
var lookupInput = new SportCourt.Web.ViewModels.BookingLookupViewModel { Phone = "0912345678" };
Check(System.ComponentModel.DataAnnotations.Validator.TryValidateObject(lookupInput,
    new System.ComponentModel.DataAnnotations.ValidationContext(lookupInput), [], true),
    "booking lookup requires only a phone number");
var emptyLookup = new SportCourt.Web.ViewModels.BookingLookupViewModel();
Check(!System.ComponentModel.DataAnnotations.Validator.TryValidateObject(emptyLookup,
    new System.ComponentModel.DataAnnotations.ValidationContext(emptyLookup), [], true),
    "booking lookup rejects an empty phone number");
var lookupController = new SportCourt.Web.Controllers.BookingLookupController(db);
await lookupController.Index(new SportCourt.Web.ViewModels.BookingLookupViewModel { Phone = "123" },
    CancellationToken.None);
Check(!lookupController.ModelState.IsValid, "booking lookup rejects invalid phone before querying SQL");
Console.WriteLine($"{checks} booking checks passed.");
if (args.Contains("--sql")) await SqlChecks.RunAsync();
