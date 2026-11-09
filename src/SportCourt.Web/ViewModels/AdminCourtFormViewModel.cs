using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SportCourt.Web.ViewModels;

public class AdminCourtFormViewModel
{
    public int? Id { get; set; }

    [Display(Name = "Môn thể thao")]
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn môn thể thao.")]
    public int SportId { get; set; }

    [Display(Name = "Tên sân")]
    [Required(ErrorMessage = "Vui lòng nhập tên sân.")]
    [StringLength(120, ErrorMessage = "Tên sân tối đa 120 ký tự.")]
    public string Name { get; set; } = "";

    [Display(Name = "Vị trí")]
    [Required(ErrorMessage = "Vui lòng nhập vị trí sân.")]
    [StringLength(255, ErrorMessage = "Vị trí tối đa 255 ký tự.")]
    public string Location { get; set; } = "";

    [Display(Name = "Mô tả")]
    public string? Description { get; set; }

    [Display(Name = "Giá mỗi giờ (VND)")]
    [Required(ErrorMessage = "Vui lòng nhập giá sân.")]
    public decimal? HourlyRate { get; set; }

    public IReadOnlyList<SelectListItem> Sports { get; set; } = [];

    public IReadOnlyList<AdminCourtImageListItemViewModel> Images { get; set; } = [];
    public IReadOnlyList<AdminCourtOpeningHourViewModel> OpeningHours { get; set; } = [];
}
