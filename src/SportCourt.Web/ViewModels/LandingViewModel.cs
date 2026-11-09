namespace SportCourt.Web.ViewModels;

public class LandingViewModel
{
    public IReadOnlyList<SportChoiceViewModel> Sports { get; set; } = [];
    public IReadOnlyList<CustomerCourtCardViewModel> FeaturedCourts { get; set; } = [];
    public int ActiveCourtCount { get; set; }
    public int CompletedBookingCount { get; set; }
}
