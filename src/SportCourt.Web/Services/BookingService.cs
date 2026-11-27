using System.Data;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;

namespace SportCourt.Web.Services;

public class BookingService(SportCourtDbContext db)
{
    private static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    public static DateTimeOffset VietnamNow => DateTimeOffset.UtcNow.ToOffset(VietnamOffset);
    public static DateTimeOffset AtVietnamTime(DateOnly date, int hour) =>
        new DateTimeOffset(date.ToDateTime(new TimeOnly(hour, 0)), VietnamOffset).ToUniversalTime();
    public static string NormalizePhone(string phone) => new(phone.Where(char.IsAsciiDigit).ToArray());
    public static bool IsValidCustomerName(string? name)
    {
        var value = name?.Trim();
        return value is { Length: >= 2 and <= 120 } &&
            Regex.IsMatch(value, @"^[\p{L}][\p{L}\p{M} .'-]*$");
    }
    public static bool IsValidVietnamPhone(string? phone) =>
        phone is not null && Regex.IsMatch(phone, @"^(?:0[35789][0-9]{8}|02[0-9]{8,9})$");
    public static decimal? CalculateTotalAmount(decimal hourlyRate, int hours)
    {
        const decimal maxAmount = 9_999_999_999.99m;
        if (hourlyRate <= 0m || hours <= 0 || hourlyRate > maxAmount / hours) return null;
        return hourlyRate * hours;
    }

    public async Task ExpirePendingAsync(int? courtId = null, CancellationToken ct = default)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await ExpirePendingInTransactionAsync(courtId, ct);
        await tx.CommitAsync(ct);
    }

    private async Task ExpirePendingInTransactionAsync(int? courtId, CancellationToken ct)
    {
        var cutoff = DateTimeOffset.UtcNow.Subtract(Payments.PaymentRules.BookingHoldDuration);
        var query = db.Bookings.Where(b => b.Status == "pending" && b.CreatedAt <= cutoff);
        if (courtId.HasValue) query = query.Where(b => b.CourtId == courtId.Value);
        var expired = await query.Where(b => !db.Payments.Any(p => p.BookingId == b.Id && p.Method == "vnpay")).ToListAsync(ct);
        if (expired.Count == 0) return;
        var ids = expired.Select(b => b.Id).ToList();
        foreach (var booking in expired) booking.Status = "cancelled";
        var attempts = await db.VnpayPaymentAttempts
            .Where(a => ids.Contains(a.BookingId) && a.Status == "pending").ToListAsync(ct);
        foreach (var attempt in attempts) attempt.Status = "expired";
        await db.SaveChangesAsync(ct);
    }

    public async Task<BookingCreateViewModel?> GetCreateAsync(int courtId, DateOnly date, CancellationToken ct)
    {
        var court = await db.Courts.AsNoTracking().FirstOrDefaultAsync(c => c.Id == courtId && c.Status == "active", ct);
        if (court is null) return null;
        var sportName = await db.Sports.Where(s => s.Id == court.SportId).Select(s => s.Name).SingleAsync(ct);
        var courtName = sportName + (court.FootballTeamSize.HasValue ? " " + court.FootballTeamSize + " người" : "") + " - Sân số " + court.CourtNumber;
        var model = new BookingCreateViewModel { CourtId = courtId, CourtName = courtName,
            Date = date, HourlyRate = court.HourlyRate, QuotedHourlyRate = court.HourlyRate };
        if (date < DateOnly.FromDateTime(VietnamNow.DateTime)) return model;
        await ExpirePendingAsync(courtId, ct);
        var start = AtVietnamTime(date, 6);
        var end = AtVietnamTime(date, 22);
        var bookings = await db.Bookings.AsNoTracking().Where(b => b.CourtId == courtId && b.Status != "cancelled"
            && b.StartsAt < end && b.EndsAt > start).Select(b => new { b.StartsAt, b.EndsAt }).ToListAsync(ct);
        var blocks = await db.CourtBlocks.AsNoTracking().Where(b => b.CourtId == courtId
            && b.StartsAt < end && b.EndsAt > start).Select(b => new { b.StartsAt, b.EndsAt }).ToListAsync(ct);
        var now = DateTimeOffset.UtcNow;
        for (var hour = 6; hour < 22; hour++)
        {
            var slotStart = AtVietnamTime(date, hour);
            var slotEnd = AtVietnamTime(date, hour + 1);
            model.Slots.Add(new BookingSlotViewModel(hour, slotStart > now
                && !bookings.Any(b => b.StartsAt < slotEnd && b.EndsAt > slotStart)
                && !blocks.Any(b => b.StartsAt < slotEnd && b.EndsAt > slotStart)));
        }
        var firstAvailable = model.Slots.FirstOrDefault(slot => slot.Available);
        if (firstAvailable is not null)
        {
            model.StartHour = firstAvailable.Hour;
            model.EndHour = firstAvailable.Hour + 1;
        }
        return model;
    }

    public async Task<(Booking? Booking, string? Error)> CreateAsync(BookingCreateViewModel input, CancellationToken ct)
    {
        if (!IsValidCustomerName(input.FullName))
            return (null, "Vui lòng nhập họ tên hợp lệ.");
        var today = DateOnly.FromDateTime(VietnamNow.DateTime);
        if (input.Date < today || input.StartHour is < 6 or > 21 || input.EndHour is < 7 or > 22 || input.EndHour <= input.StartHour)
            return (null, "Ngày hoặc khung giờ không hợp lệ.");
        var phone = NormalizePhone(input.Phone ?? "");
        if (!IsValidVietnamPhone(phone))
            return (null, "Số điện thoại không hợp lệ.");
        var start = AtVietnamTime(input.Date, input.StartHour);
        var end = AtVietnamTime(input.Date, input.EndHour);
        if (start <= DateTimeOffset.UtcNow) return (null, "Khung giờ đã bắt đầu. Vui lòng chọn lại.");
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await ExpirePendingInTransactionAsync(input.CourtId, ct);
        var court = await db.Courts.FirstOrDefaultAsync(c => c.Id == input.CourtId && c.Status == "active", ct);
        if (court is null) { await tx.CommitAsync(ct); return (null, "Sân hiện không nhận đặt lịch."); }
        if (court.HourlyRate <= 0 || court.HourlyRate != input.QuotedHourlyRate)
        { await tx.CommitAsync(ct); return (null, "Giá sân đã thay đổi. Vui lòng xem lại trước khi đặt."); }
        var totalAmount = CalculateTotalAmount(court.HourlyRate, input.EndHour - input.StartHour);
        if (totalAmount is null)
        { await tx.CommitAsync(ct); return (null, "Tổng tiền vượt giới hạn. Vui lòng chọn ít giờ hơn hoặc liên hệ nhân viên."); }
        var occupied = await db.Bookings.AnyAsync(b => b.CourtId == court.Id && b.Status != "cancelled"
            && b.StartsAt < end && b.EndsAt > start, ct);
        var blocked = await db.CourtBlocks.AnyAsync(b => b.CourtId == court.Id
            && b.StartsAt < end && b.EndsAt > start, ct);
        if (occupied || blocked) { await tx.CommitAsync(ct); return (null, "Khung giờ vừa được đặt hoặc tạm khóa. Vui lòng chọn lại."); }
        var customer = await db.Customers.FirstOrDefaultAsync(c => c.Phone == phone, ct);
        if (customer is null)
        {
            customer = new Customer { FullName = input.FullName.Trim(), Phone = phone, CreatedAt = DateTimeOffset.UtcNow };
            db.Customers.Add(customer);
            await db.SaveChangesAsync(ct);
        }
        var code = Convert.ToHexString(RandomNumberGenerator.GetBytes(8));
        var booking = new Booking { BookingCode = code, CourtId = court.Id, CustomerId = customer.Id,
            StartsAt = start, EndsAt = end, TotalAmount = totalAmount.Value,
            Status = "pending", Notes = input.Notes?.Trim(), CreatedAt = DateTimeOffset.UtcNow };
        db.Bookings.Add(booking);
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return (booking, null);
    }

    public async Task<BookingSummaryViewModel?> GetSummaryAsync(int id, CancellationToken ct)
    {
        var row = await (from b in db.Bookings.AsNoTracking()
            join c in db.Courts on b.CourtId equals c.Id
            join sport in db.Sports on c.SportId equals sport.Id
            join customer in db.Customers on b.CustomerId equals customer.Id
            where b.Id == id
            select new BookingSummaryViewModel { Id = b.Id, BookingCode = b.BookingCode,
                CourtName = sport.Name + (c.FootballTeamSize.HasValue ? " " + c.FootballTeamSize + " người" : "") + " - Sân số " + c.CourtNumber, CustomerName = customer.FullName, Phone = customer.Phone,
                StartsAt = b.StartsAt, EndsAt = b.EndsAt, CreatedAt = b.CreatedAt,
                TotalAmount = b.TotalAmount, Status = b.Status }).FirstOrDefaultAsync(ct);
        if (row is null) return null;
        row.PaidAmount = await db.Payments.Where(p => p.BookingId == id).SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
        row.HasPendingAttempt = await db.VnpayPaymentAttempts.AnyAsync(a => a.BookingId == id && a.Status == "pending", ct);
        return row;
    }

    public async Task<string> ChangeStatusAsync(int id, string action, CancellationToken ct)
    {
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
        await ExpirePendingInTransactionAsync(null, ct);
        var booking = await db.Bookings.FirstOrDefaultAsync(b => b.Id == id, ct);
        if (booking is null) { await tx.CommitAsync(ct); return "Không tìm thấy đơn."; }
        var paid = await db.Payments.Where(p => p.BookingId == id).SumAsync(p => (decimal?)p.Amount, ct) ?? 0;
        if (action == "cancel")
        {
            var pendingAttempt = await db.VnpayPaymentAttempts.AnyAsync(a => a.BookingId == id && a.Status == "pending", ct);
            if (booking.Status != "pending" || paid > 0 || pendingAttempt)
            { await tx.CommitAsync(ct); return "Đơn không còn đủ điều kiện hủy."; }
            booking.Status = "cancelled";
        }
        else if (action == "complete")
        {
            if (booking.Status != "confirmed" || booking.EndsAt > DateTimeOffset.UtcNow || paid < booking.TotalAmount)
            { await tx.CommitAsync(ct); return "Chỉ hoàn thành đơn đã xác nhận, hết giờ và thu đủ tiền."; }
            booking.Status = "completed";
        }
        else { await tx.CommitAsync(ct); return "Thao tác không hợp lệ."; }
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        return "Đã cập nhật đơn.";
    }
}
