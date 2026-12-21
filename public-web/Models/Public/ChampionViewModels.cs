namespace PublicWeb.Models.Public;

public class ChampionsPageViewModel
{
    public string LeagueName { get; set; } = string.Empty;
    public string LeagueSlug { get; set; } = string.Empty;
    public ChampionsFilterViewModel Filters { get; set; } = new();
    public List<ChampionGroupViewModel> Groups { get; set; } = new();
    public int TotalCount { get; set; }
    public bool HasAnnualFinal { get; set; }
    public bool ShowAnnual { get; set; }
    public List<AnnualFinalViewModel> AnnualFinals { get; set; } = new();
}

public class AnnualFinalViewModel
{
    public string DivisionName { get; set; } = string.Empty;
    public string DivisionSlug { get; set; } = string.Empty;
    public TeamViewModel Apertura { get; set; } = new();
    public TeamViewModel Clausura { get; set; } = new();
    public bool SameChampion { get; set; }
    public DateOnly? MatchDate { get; set; }
    public string? StartTime { get; set; }
    public string? FieldName { get; set; }
    public TeamViewModel? Home { get; set; }
    public TeamViewModel? Away { get; set; }
    public int? HomeGoals { get; set; }
    public int? AwayGoals { get; set; }
    public int? HomePenalties { get; set; }
    public int? AwayPenalties { get; set; }
    public TeamViewModel? Winner { get; set; }
}

public class ChampionsFilterViewModel
{
    public int? SelectedYear { get; set; }
    public string? SelectedChampionship { get; set; }
    public string? SelectedChampionshipSlug { get; set; }
    public string? SelectedDivision { get; set; }
    public string? SelectedDivisionSlug { get; set; }
    public List<int> Years { get; set; } = new();
    public List<ChampionNamedOptionViewModel> Championships { get; set; } = new();
    public List<ChampionNamedOptionViewModel> Divisions { get; set; } = new();
}

public class ChampionNamedOptionViewModel
{
    public string Name { get; set; } = string.Empty;
    public string Slug { get; set; } = string.Empty;
    public int? Year { get; set; }
}

public class ChampionGroupViewModel
{
    public int Year { get; set; }
    public string ChampionshipName { get; set; } = string.Empty;
    public string ChampionshipSlug { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public int ChampionCount { get; set; }
    public int DivisionCount { get; set; }
    public List<ChampionCardViewModel> Champions { get; set; } = new();
}

public class ChampionCardViewModel
{
    public Guid Id { get; set; }
    public TeamViewModel Team { get; set; } = new();
    public int Year { get; set; }
    public string ChampionshipName { get; set; } = string.Empty;
    public string ChampionshipSlug { get; set; } = string.Empty;
    public string DivisionName { get; set; } = string.Empty;
    public string DivisionSlug { get; set; } = string.Empty;
    public Guid? SeasonId { get; set; }
    public DateOnly? WonAt { get; set; }
    public bool IsCurrent { get; set; }
    public int PhotoCount { get; set; }
    public string? CoverImageUrl { get; set; }
    public string? CoverThumbUrl { get; set; }
    public string DetailPath { get; set; } = string.Empty;
}

public class ChampionDetailViewModel
{
    public Guid Id { get; set; }
    public string LeagueName { get; set; } = string.Empty;
    public string LeagueSlug { get; set; } = string.Empty;
    public TeamViewModel Team { get; set; } = new();
    public int Year { get; set; }
    public string ChampionshipName { get; set; } = string.Empty;
    public string ChampionshipSlug { get; set; } = string.Empty;
    public string DivisionName { get; set; } = string.Empty;
    public string DivisionSlug { get; set; } = string.Empty;
    public DateOnly? WonAt { get; set; }
    public bool IsCurrent { get; set; }
    public string DetailPath { get; set; } = string.Empty;
    public string TeamPath { get; set; } = string.Empty;
    public List<ChampionPhotoViewModel> Photos { get; set; } = new();
    public ChampionCampaignViewModel? Campaign { get; set; }
}

public class ChampionPhotoViewModel
{
    public Guid Id { get; set; }
    public string ImageUrl { get; set; } = string.Empty;
    public string? ThumbUrl { get; set; }
    public string? Caption { get; set; }
    public int DisplayOrder { get; set; }
    public bool IsCover { get; set; }
}

public class ChampionCampaignViewModel
{
    public int Played { get; set; }
    public int Points { get; set; }
    public int Wins { get; set; }
    public int Draws { get; set; }
    public int Losses { get; set; }
    public int GoalsFor { get; set; }
}

public class TeamHonoursViewModel
{
    public string LeagueSlug { get; set; } = string.Empty;
    public int TitleCount { get; set; }
    public List<ChampionCardViewModel> Titles { get; set; } = new();
}
