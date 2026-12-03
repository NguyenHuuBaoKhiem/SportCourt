using Microsoft.EntityFrameworkCore;
using SportCourt.Web.Data;
using SportCourt.Web.Models;
using SportCourt.Web.Services.Payments;

namespace SportCourt.Web.Services.Reports;

public static class BookingAttention
{
    public static string? Label(string? attention) => attention switch
    {
        "ended-unpaid" => "Đã hết giờ chơi, còn thiếu tiền",
        "ended-paid" => "Đủ tiền, hết giờ, chưa hoàn thành",
        "cancelled-paid" => "Đơn đã hủy nhưng có tiền thu",
        "expired-pending" => "Chờ cọc đã quá hạn giữ chỗ",
        _ => null
    };
    public static IQueryable<Booking> Filter(SportCourtDbContext db, IQueryable<Booking> bookings,
        string? attention, DateTimeOffset now)
    {
        var cutoff = now - PaymentRules.BookingHoldDuration;
        return attention switch
        {
            "ended-unpaid" => bookings.Where(b => b.Status == "confirmed" && b.EndsAt <= now &&
                (db.Payments.Where(p => p.BookingId == b.Id).Sum(p => (decimal?)p.Amount) ?? 0m) < b.TotalAmount),
            "ended-paid" => bookings.Where(b => b.Status == "confirmed" && b.EndsAt <= now &&
                (db.Payments.Where(p => p.BookingId == b.Id).Sum(p => (decimal?)p.Amount) ?? 0m) >= b.TotalAmount),
            "cancelled-paid" => bookings.Where(b => b.Status == "cancelled" && db.Payments.Any(p => p.BookingId == b.Id && p.Amount > 0)),
            "expired-pending" => bookings.Where(b => b.Status == "pending" && b.CreatedAt <= cutoff &&
                !db.Payments.Any(p => p.BookingId == b.Id && p.Method == "vnpay")),
            _ => bookings
        };
    }
}
