namespace SportCourt.Web.ViewModels;

public class CourtBlockListItemViewModel
{
    public int Id { get; set; }
    public string CourtName { get; set; } = "";
    public DateTimeOffset StartsAt { get; set; }
    public DateTimeOffset EndsAt { get; set; }
    public string? Reason { get; set; }
}
