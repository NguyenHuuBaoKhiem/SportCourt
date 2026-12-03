using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.Services;
using SportCourt.Web.Services.Payments;
using SportCourt.Web.Services.Reports;

if (!args.Contains("--apply"))
{
    Console.WriteLine("Manual local demo seeder. Pass --apply to add a dated dataset. No existing records are deleted or modified.");
    return;
}
var connection = Environment.GetEnvironmentVariable("SPORTCOURT_TEST_CONNECTION") ?? throw new Exception("Set SPORTCOURT_TEST_CONNECTION locally.");
var target = new SqlConnectionStringBuilder(connection);
if (target.DataSource != "127.0.0.1,14333" || target.InitialCatalog != "SportCourtManager")
    throw new Exception("This seeder only supports local SportCourtManager at 127.0.0.1,14333.");
await using var db = new SportCourtDbContext(new DbContextOptionsBuilder<SportCourtDbContext>().UseSqlServer(connection).Options);
var now = DateTimeOffset.FromUnixTimeSeconds(DateTimeOffset.UtcNow.ToUnixTimeSeconds());
var today = ReportDates.VietnamDate(now);
var marker = $"SportCourtDemo:Analytics:v1:{today:yyyyMMdd}";
await using var transaction = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
if (await db.Bookings.AnyAsync(b => b.Notes != null && b.Notes.Contains(marker)))
{
    Console.WriteLine($"Dataset for {today:yyyy-MM-dd} already exists; nothing changed.");
    return;
}
var courts = await db.Courts.AsNoTracking().Where(c => c.Status == "active" && c.HourlyRate > 0)
    .OrderBy(c => c.SportId).ThenBy(c => c.Id).ToListAsync();
if (courts.Count == 0) throw new Exception("No active courts; add courts in the app first.");
var rangeStart = BookingService.AtVietnamTime(today.AddDays(-29), 6);
var rangeEnd = BookingService.AtVietnamTime(today.AddDays(8), 22);
var occupied = await db.Bookings.AsNoTracking().Where(b => b.Status != "cancelled" && b.StartsAt < rangeEnd && b.EndsAt > rangeStart)
    .Select(b => new Occupied(b.CourtId, b.StartsAt, b.EndsAt)).ToListAsync();
occupied.AddRange(await db.CourtBlocks.AsNoTracking().Where(b => b.StartsAt < rangeEnd && b.EndsAt > rangeStart)
    .Select(b => new Occupied(b.CourtId, b.StartsAt, b.EndsAt)).ToListAsync());
var existingCount = await db.Bookings.CountAsync();
var phones = (await db.Customers.Select(c => c.Phone).ToListAsync()).ToHashSet();
var random = new Random(today.DayNumber);
string[] names = ["Nguyễn Hoàng Nam", "Trần Minh Đức", "Lê Thảo Nguyên", "Phạm Gia Hân", "Võ Nhật Minh", "Đặng Tuấn Kiệt", "Bùi Ngọc Mai", "Đỗ Khánh Linh", "Hồ Quang Huy", "Dương Thu Hà", "Ngô Hải Đăng", "Vũ Phương Anh", "Đinh Thanh Tùng", "Mai Bảo Ngọc", "Trịnh Quốc Bảo", "Lý Yến Nhi", "Nguyễn Đức Anh", "Trần Thùy Dương", "Lê Hữu Phúc", "Phạm Minh Châu", "Võ Hoàng Long", "Đặng Ngọc Ánh", "Bùi Thành Đạt", "Đỗ Mỹ Linh", "Hồ Anh Tuấn", "Dương Ngọc Trâm", "Ngô Trung Hiếu", "Vũ Hải Yến", "Đinh Gia Bảo", "Mai Thanh Hà", "Trịnh Minh Quân", "Lý Khánh Vy"];
var customers = new List<Customer>();
foreach (var name in names)
{
    string phone;
    do { phone = "09" + random.Next(10000000, 100000000); } while (!phones.Add(phone));
    var customer = new Customer { FullName = name, Phone = phone, CreatedAt = rangeStart.AddDays(-10), Notes = marker + " | Liên hệ giả lập cho trình diễn, không dùng để liên lạc." };
    if (!BookingService.IsValidCustomerName(name) || !BookingService.IsValidVietnamPhone(phone) || phone.Length != 10) throw new Exception("Invalid demo contact.");
    customers.Add(customer); db.Customers.Add(customer);
}
await db.SaveChangesAsync();
var added = new List<Booking>(); var payments = new List<Payment>();
var sequence = 0; var skipped = 0;
DateTimeOffset? FindSlot(Court court, DateOnly day, int duration, bool? inPast = null, int shift = 0)
{
    var hours = Enumerable.Range(6, 17 - duration).ToList();
    if (shift != 0) hours = hours.Skip(shift % hours.Count).Concat(hours.Take(shift % hours.Count)).ToList();
    foreach (var hour in hours)
    {
        var start = BookingService.AtVietnamTime(day, hour); var end = start.AddHours(duration);
        if (inPast == true && end.AddMinutes(45) > now || inPast == false && start <= now.AddMinutes(10)) continue;
        if (!occupied.Any(o => o.CourtId == court.Id && o.Start < end && o.End > start)) return start;
    }
    return null;
}
async Task Add(Court court, DateTimeOffset start, int hours, string state, DateTimeOffset created, bool fullyPaid, string detail)
{
    var end = start.AddHours(hours);
    if (created >= start || created > now) throw new Exception("Invalid creation time.");
    var total = BookingService.CalculateTotalAmount(court.HourlyRate, hours) ?? throw new Exception("Invalid court price.");
    var customer = customers[sequence % customers.Count];
    var code = $"SC{today:yyMMdd}{++sequence:D4}";
    if (await db.Bookings.AnyAsync(b => b.BookingCode == code)) throw new Exception("Demo booking code already used.");
    var booking = new Booking { BookingCode = code, CourtId = court.Id, CustomerId = customer.Id, StartsAt = start,
        EndsAt = end, CreatedAt = created, TotalAmount = total, Status = state, Notes = marker + " | " + detail };
    db.Bookings.Add(booking); await db.SaveChangesAsync(); added.Add(booking);
    if (state != "cancelled") occupied.Add(new(court.Id, start, end));
    var deposit = PaymentRules.CalculateDeposit(total);
    // Demonstration records only. These are not real gateway responses or external transactions.
    if (state is "confirmed" or "completed" || state == "cancelled" && fullyPaid)
    {
        var paidAt = created.AddMinutes(2);
        if (paidAt > now) paidAt = now;
        var payment = new Payment { BookingId = booking.Id, Amount = deposit, Method = "vnpay", PaidAt = paidAt,
            Note = marker + " | Cọc 30% mô phỏng, không phải giao dịch thực với VNPay." };
        db.Payments.Add(payment); await db.SaveChangesAsync(); payments.Add(payment);
        db.VnpayPaymentAttempts.Add(new VnpayPaymentAttempt { BookingId = booking.Id, PaymentId = payment.Id,
            TxnRef = "DEMO-" + marker.Split(':')[^1] + "-" + sequence, Amount = deposit, Status = "succeeded", ResponseCode = "00",
            CreatedAt = created.AddMinutes(1), ExpiresAt = created.Add(PaymentRules.BookingHoldDuration), CompletedAt = paidAt });
        if (fullyPaid && state != "cancelled")
        {
            var remainingAt = end.AddMinutes(5 + sequence % 30);
            if (remainingAt > now) remainingAt = now;
            if (remainingAt < payment.PaidAt) remainingAt = payment.PaidAt;
            var remaining = new Payment { BookingId = booking.Id, Amount = total - deposit, Method = sequence % 2 == 0 ? "cash" : "transfer", PaidAt = remainingAt, Note = marker + " | Thu phần còn lại mô phỏng." };
            db.Payments.Add(remaining); payments.Add(remaining);
        }
    }
    else if (state == "cancelled")
        db.VnpayPaymentAttempts.Add(new VnpayPaymentAttempt { BookingId = booking.Id, TxnRef = "DEMO-" + marker.Split(':')[^1] + "-" + sequence,
            Amount = deposit, Status = "failed", ResponseCode = "24", CreatedAt = created.AddMinutes(1), ExpiresAt = created.AddMinutes(20), CompletedAt = created.AddMinutes(4) });
    await db.SaveChangesAsync();
}
// Completed work, cancelled orders with/without deposits, and outstanding balances over 29 days.
for (var offset = -29; offset < 0; offset++)
foreach (var court in courts)
{
    var count = 1 + (Math.Abs(offset) + court.Id) % 3;
    for (var i = 0; i < count; i++)
    {
        var hours = (i + court.Id + Math.Abs(offset)) % 3 == 0 ? 2 : 1;
        var slot = FindSlot(court, today.AddDays(offset), hours, true, (Math.Abs(offset) * 3 + i * 5 + court.Id) % 12);
        if (slot is null) { skipped++; continue; }
        var kind = sequence % 20;
        var state = kind < 14 ? "completed" : kind < 17 ? "cancelled" : "confirmed";
        var full = state == "completed" || kind is 16 or 19;
        await Add(court, slot.Value, hours, state, slot.Value.AddDays(-1 - sequence % 4), full,
            state == "completed" ? "Đã chơi và thu đủ." : state == "cancelled" ? full ? "Khách hủy sau cọc, cần đối soát." : "Khách hủy trước khi cọc." : full ? "Đủ tiền, chưa đánh dấu hoàn thành." : "Đã chơi, còn phần tiền phải thu.");
    }
}
// Today's overview: completed play, unpaid sessions, uncompleted sessions and upcoming reservations.
foreach (var court in courts)
{
    foreach (var scenario in new[] { (State: "completed", Full: true), (State: "confirmed", Full: false), (State: "confirmed", Full: true) })
    {
        var slot = FindSlot(court, today, 1, true);
        if (slot is null) { skipped++; continue; }
        await Add(court, slot.Value, 1, scenario.State, BookingService.AtVietnamTime(today, 0).AddMinutes(10 + sequence % 60), scenario.Full, "Lịch hôm nay · " + (scenario.State == "completed" ? "Đã chơi và thu đủ." : scenario.Full ? "Đủ tiền, chờ hoàn thành." : "Còn phải thu sau giờ chơi."));
    }
    var upcoming = FindSlot(court, today, 2, false);
    if (upcoming.HasValue) await Add(court, upcoming.Value, 2, "confirmed", now.AddMinutes(-30), false, "Lịch hôm nay · Sắp chơi, đã cọc 30%.");
    else skipped++;
}
// Upcoming play booked in advance makes creation dates, cash dates and play dates visibly different.
for (var day = 1; day <= 7; day++)
foreach (var court in courts)
{
    var slot = FindSlot(court, today.AddDays(day), day % 3 == 0 ? 2 : 1, false, (day * 2 + court.Id) % 12);
    if (slot is null) { skipped++; continue; }
    await Add(court, slot.Value, day % 3 == 0 ? 2 : 1, "confirmed", now.AddMinutes(-30 - day * 10 - court.Id % 20), false, "Đặt trước cho lịch chơi sắp tới, đã cọc 30%.");
}
// These holds intentionally obey normal expiry. Do not keep fake pending rows alive after 20 minutes.
foreach (var court in courts.Take(3))
{
    var slot = FindSlot(court, today, 1, false) ?? FindSlot(court, today.AddDays(1), 1, false);
    if (slot.HasValue) await Add(court, slot.Value, 1, "pending", now.AddMinutes(-2), false, "Khách đang giữ chỗ, chưa thanh toán cọc.");
    else skipped++;
}
foreach (var booking in added)
{
    var paid = payments.Where(p => p.BookingId == booking.Id).Sum(p => p.Amount);
    if (paid > booking.TotalAmount || payments.Any(p => p.BookingId == booking.Id && (p.PaidAt < booking.CreatedAt || p.PaidAt > now))) throw new Exception("Invalid payment chronology or amount.");
    if (booking.Status == "completed" && (booking.EndsAt > now || paid != booking.TotalAmount)) throw new Exception("Invalid completion.");
    if (booking.Status == "confirmed" && paid < PaymentRules.CalculateDeposit(booking.TotalAmount)) throw new Exception("Missing deposit.");
    if (booking.Status == "pending" && (paid != 0 || now - booking.CreatedAt >= PaymentRules.CustomerPaymentDuration)) throw new Exception("Invalid hold.");
}
if (await db.Bookings.CountAsync() != existingCount + added.Count) throw new Exception("Unexpected row count.");
await transaction.CommitAsync();
Console.WriteLine($"Added {customers.Count} synthetic customers, {added.Count} bookings, {payments.Count} payments across {courts.Count} existing courts. Skipped {skipped} unavailable scenarios.");
Console.WriteLine("States: " + string.Join(", ", added.GroupBy(b => b.Status).Select(g => $"{g.Key}={g.Count()}")));
Console.WriteLine("Payments: " + string.Join(", ", payments.GroupBy(p => p.Method).Select(g => $"{g.Key}={g.Count()}")));
var overview = await OverviewReader.ReadAsync(db);
var report = await AnalyticsReader.ReadAsync(db, new(today.AddDays(-6), today));
Console.WriteLine($"Today: cash={overview.TodayRevenue}, schedule={overview.TodayScheduleCount}, valid holds={overview.PendingBookings}.");
Console.WriteLine($"Last 7 days: cash={report.Totals.ReceivedAmount}, created orders={report.CreatedBookings}, booked hours={report.BookedHours}.");
Console.WriteLine("All existing data preserved. VNPay records are local simulations; no external payment API was called.");
internal sealed record Occupied(int CourtId, DateTimeOffset Start, DateTimeOffset End);
