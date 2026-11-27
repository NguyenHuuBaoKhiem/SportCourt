namespace SportCourt.Web.ViewModels;

public class SportChoiceViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string Code { get; set; } = "";
}

public class CustomerCourtCardViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string SportName { get; set; } = "";
    public string SportCode { get; set; } = "";
    public int? FootballTeamSize { get; set; }
    public decimal HourlyRate { get; set; }
    public string? ImageUrl { get; set; }
    public string? ImageAltText { get; set; }
}

public class CustomerHomeViewModel
{
    public IReadOnlyList<SportChoiceViewModel> Sports { get; set; } = [];
    public IReadOnlyList<CustomerCourtCardViewModel> FeaturedCourts { get; set; } = [];
}

public class CustomerCourtListViewModel
{
    public IReadOnlyList<SportChoiceViewModel> Sports { get; set; } = [];
    public int? SelectedSportId { get; set; }
    public int? SelectedFootballTeamSize { get; set; }
    public IReadOnlyList<CustomerCourtCardViewModel> Courts { get; set; } = [];
}

public class CustomerCourtImageViewModel
{
    public string ImageUrl { get; set; } = "";
    public string? AltText { get; set; }
}

public class CustomerOpeningHourViewModel
{
    public byte DayOfWeek { get; set; }
    public TimeOnly OpensAt { get; set; }
    public TimeOnly ClosesAt { get; set; }
}

public class CustomerCourtDetailsViewModel
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string SportName { get; set; } = "";
    public int? FootballTeamSize { get; set; }
    public string? Description { get; set; }
    public decimal HourlyRate { get; set; }
    public IReadOnlyList<CustomerCourtImageViewModel> Images { get; set; } = [];
    public IReadOnlyList<CustomerOpeningHourViewModel> OpeningHours { get; set; } = [];
}
