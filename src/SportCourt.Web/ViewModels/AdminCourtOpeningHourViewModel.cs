namespace SportCourt.Web.ViewModels;

public class AdminCourtOpeningHourViewModel
{
    public byte DayOfWeek { get; set; }
    public TimeOnly OpensAt { get; set; }
    public TimeOnly ClosesAt { get; set; }
}
