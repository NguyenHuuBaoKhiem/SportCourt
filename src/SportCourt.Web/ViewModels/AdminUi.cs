using System.Globalization;

namespace SportCourt.Web.ViewModels;

public static class AdminUi
{
    private static readonly CultureInfo Vietnamese = CultureInfo.GetCultureInfo("vi-VN");

    public static string Money(decimal amount) => $"{amount.ToString("N0", Vietnamese)} ₫";

    public static string Status(string status) => status switch
    {
        "pending" => "Chờ cọc",
        "confirmed" => "Đã xác nhận",
        "completed" => "Hoàn thành",
        "cancelled" => "Đã hủy",
        "active" => "Hoạt động",
        "inactive" => "Tạm ngừng",
        _ => status
    };
}
