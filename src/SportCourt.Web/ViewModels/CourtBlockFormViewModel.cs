using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SportCourt.Web.ViewModels;

public class CourtBlockFormViewModel
{
    [Display(Name = "Sân")]
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn sân.")]
    public int CourtId { get; set; }

    [Display(Name = "Ngày khóa (giờ Việt Nam)")]
    [DataType(DataType.Date)]
    [BindRequired]
    public DateOnly Date { get; set; } = DateOnly.FromDateTime(DateTime.UtcNow.AddHours(7));

    [Display(Name = "Bắt đầu")]
    [BindRequired]
    [Range(6, 21, ErrorMessage = "Giờ bắt đầu phải từ 06:00 đến 21:00.")]
    public int StartHour { get; set; } = 6;

    [Display(Name = "Kết thúc")]
    [BindRequired]
    [Range(7, 22, ErrorMessage = "Giờ kết thúc phải từ 07:00 đến 22:00.")]
    public int EndHour { get; set; } = 7;

    [Display(Name = "Lý do khóa")]
    [Required(ErrorMessage = "Vui lòng nhập lý do khóa.")]
    [StringLength(255, ErrorMessage = "Lý do tối đa 255 ký tự.")]
    public string Reason { get; set; } = "";

    public IReadOnlyList<SelectListItem> Courts { get; set; } = [];
}
