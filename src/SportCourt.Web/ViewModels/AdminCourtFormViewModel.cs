using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace SportCourt.Web.ViewModels;

public class AdminCourtFormViewModel
{
    public int? Id { get; set; }

    [Display(Name = "Môn thể thao")]
    [Range(1, int.MaxValue, ErrorMessage = "Vui lòng chọn môn thể thao.")]
    public int SportId { get; set; }

    [Display(Name = "Loại sân bóng đá")]
    public int? FootballTeamSize { get; set; }

    public int? FootballSportId { get; set; }

    [Display(Name = "Số sân")]
    [Required(ErrorMessage = "Vui lòng nhập số sân.")]
    [Range(1, int.MaxValue, ErrorMessage = "Số sân phải là số nguyên lớn hơn 0.")]
    public int? CourtNumber { get; set; }

    [Display(Name = "Mô tả")]
    public string? Description { get; set; }

    [Display(Name = "Giá mỗi giờ (VND)")]
    [Required(ErrorMessage = "Vui lòng nhập giá sân.")]
    public decimal? HourlyRate { get; set; }

    public IReadOnlyList<SelectListItem> Sports { get; set; } = [];

    public IReadOnlyList<AdminCourtImageListItemViewModel> Images { get; set; } = [];
    public IReadOnlyList<AdminCourtOpeningHourViewModel> OpeningHours { get; set; } = [];
}
