namespace SportCourt.Web.ViewModels;

public class AdminCourtListItemViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string SportName { get; set; } = "";
    public string SportCode { get; set; } = "";
    public int? FootballTeamSize { get; set; }
    public decimal HourlyRate { get; set; }
    public string Status { get; set; } = "";
}
