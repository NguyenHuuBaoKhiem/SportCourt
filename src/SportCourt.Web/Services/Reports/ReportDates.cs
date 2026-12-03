namespace SportCourt.Web.Services.Reports;

public static class ReportDates
{
    public const int MaxDays = 366;
    public static readonly TimeSpan VietnamOffset = TimeSpan.FromHours(7);
    public static DateOnly VietnamDate(DateTimeOffset value) => DateOnly.FromDateTime(value.ToOffset(VietnamOffset).DateTime);
    public static string? Validate(DateOnly from, DateOnly to) =>
        from == DateOnly.MinValue || to == DateOnly.MaxValue ? "Ngày nhập nằm ngoài khoảng hỗ trợ."
        : from > to ? "Ngày kết thúc không được trước ngày bắt đầu."
        : to.DayNumber - from.DayNumber + 1 > MaxDays ? "Khoảng báo cáo tối đa 366 ngày (tính cả ngày đầu và ngày cuối)." : null;
    public static (DateTimeOffset Start, DateTimeOffset End) Bounds(DateOnly from, DateOnly to)
    {
        if (Validate(from, to) is { } error) throw new ArgumentOutOfRangeException(nameof(to), error);
        return (new(from.ToDateTime(TimeOnly.MinValue), VietnamOffset), new(to.AddDays(1).ToDateTime(TimeOnly.MinValue), VietnamOffset));
    }
}
