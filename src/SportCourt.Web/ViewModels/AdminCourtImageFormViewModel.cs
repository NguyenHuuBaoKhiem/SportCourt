using System.ComponentModel.DataAnnotations;

namespace SportCourt.Web.ViewModels;

public class AdminCourtImageFormViewModel
{
    public int CourtId { get; set; }
    public int? Id { get; set; }

    [Display(Name = "URL ảnh")]
    [Required(ErrorMessage = "Vui lòng nhập URL ảnh.")]
    [StringLength(1000, ErrorMessage = "URL ảnh tối đa 1000 ký tự.")]
    public string ImageUrl { get; set; } = "";

    [Display(Name = "Mô tả ảnh")]
    [StringLength(200, ErrorMessage = "Mô tả ảnh tối đa 200 ký tự.")]
    public string? AltText { get; set; }

    [Display(Name = "Thứ tự hiển thị")]
    [Range(0, int.MaxValue, ErrorMessage = "Thứ tự phải là số nguyên không âm.")]
    public int SortOrder { get; set; }
}
