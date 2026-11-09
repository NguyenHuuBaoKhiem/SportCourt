namespace SportCourt.Web.ViewModels;

public class AdminCourtImageListItemViewModel
{
    public int Id { get; set; }
    public string ImageUrl { get; set; } = "";
    public string? AltText { get; set; }
    public int SortOrder { get; set; }
}
