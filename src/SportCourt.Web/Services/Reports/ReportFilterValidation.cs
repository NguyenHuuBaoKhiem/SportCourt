using System.Globalization;
using Microsoft.AspNetCore.Http;

namespace SportCourt.Web.Services.Reports;

public static class ReportFilterValidation
{
    // A filter has one meaning in the form, URL and exported file. Do not let model binding
    // silently select one of multiple conflicting values or default a supplied empty date.
    public static string? ValidateQuery(IQueryCollection query)
    {
        foreach (var key in new[] { "from", "to", "sportId", "courtId", "group" })
        {
            if (!query.TryGetValue(key, out var values)) continue;
            if (values.Count != 1) return "Mỗi bộ lọc chỉ được có một giá trị. Vui lòng chọn lại bộ lọc.";
            var value = values[0] ?? "";
            if (key is "from" or "to")
            {
                if (!DateOnly.TryParseExact(value, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _))
                    return "Ngày không hợp lệ. Vui lòng chọn đầy đủ ngày bắt đầu và ngày kết thúc.";
            }
            else if (key is "sportId" or "courtId")
            {
                // Empty means all courts/sports; any supplied identifier must be a positive integer.
                if (value.Length > 0 && (!int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id <= 0))
                    return "Môn thể thao hoặc sân không hợp lệ. Vui lòng chọn lại.";
            }
            else if (value is not ("day" or "month")) return "Chỉ hỗ trợ tổng hợp theo ngày hoặc tháng.";
        }
        return null;
    }
}
