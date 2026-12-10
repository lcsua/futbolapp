using FootballManager.Api.Helpers;
using FootballManager.Api.Models.Public;
using FootballManager.Application.UseCases.Leagues.LeagueChampions;
using FootballManager.Domain.Entities;

namespace FootballManager.Api.Services.Public;

/// <summary>
/// Maps registered league titles for the public hall of fame. Never reads standings
/// to invent champions and never exposes admin notes.
/// </summary>
internal static class PublicChampionsComposer
{
    public static LeagueChampionsPagePublicDto ComposePage(
        League league,
        IReadOnlyList<LeagueChampion> all,
        int? year,
        string? championship,
        string? division,
        Guid? teamId,
        Func<Team, TeamPublicDto> mapTeam)
    {
        var currentKeys = BuildCurrentKeys(all);
        var cards = all.Select(c => ToCard(league.Slug, c, mapTeam, currentKeys)).ToList();

        var years = cards.Select(c => c.Year).Distinct().OrderByDescending(y => y).ToList();
        var championshipOptions = cards
            .GroupBy(c => (c.Year, c.ChampionshipSlug))
            .Select(g => g.First())
            .OrderByDescending(c => c.Year)
            .ThenBy(c => c.ChampionshipName, StringComparer.OrdinalIgnoreCase)
            .Select(c => new LeagueChampionNamedOptionPublicDto
            {
                Name = c.ChampionshipName,
                Slug = c.ChampionshipSlug,
                Year = c.Year
            })
            .ToList();

        var selectedYear = year;
        var selectedChampionshipSlug = Normalize(championship);
        var selectedDivisionSlug = Normalize(division);

        if (!teamId.HasValue && !selectedYear.HasValue && string.IsNullOrEmpty(selectedChampionshipSlug))
        {
            // Newest edition by WonAt within the latest year — not alphabetical championship name.
            var newest = cards
                .OrderByDescending(c => c.Year)
                .ThenByDescending(c => c.WonAt)
                .FirstOrDefault();
            if (newest != null)
            {
                selectedYear = newest.Year;
                selectedChampionshipSlug = newest.ChampionshipSlug;
            }
        }

        // Scope year/championship/team first so division options stay available after filtering.
        var scoped = cards.AsEnumerable();
        if (teamId.HasValue)
            scoped = scoped.Where(c => c.Team.Id == teamId.Value);
        if (selectedYear.HasValue)
            scoped = scoped.Where(c => c.Year == selectedYear.Value);
        if (!string.IsNullOrEmpty(selectedChampionshipSlug))
            scoped = scoped.Where(c => c.ChampionshipSlug == selectedChampionshipSlug);

        var scopedCards = scoped.ToList();
        var divisionOptions = scopedCards
            .GroupBy(c => c.DivisionSlug)
            .Select(g => g.First())
            .OrderBy(c => c.DivisionName, StringComparer.OrdinalIgnoreCase)
            .Select(c => new LeagueChampionNamedOptionPublicDto
            {
                Name = c.DivisionName,
                Slug = c.DivisionSlug,
                Year = selectedYear
            })
            .ToList();

        var visible = scopedCards.AsEnumerable();
        if (!string.IsNullOrEmpty(selectedDivisionSlug))
            visible = visible.Where(c => c.DivisionSlug == selectedDivisionSlug);
        var visibleCards = visible.ToList();

        // Only name a championship when the slug filter is explicit — year-only means "Todos".
        var selectedChampionshipName = string.IsNullOrEmpty(selectedChampionshipSlug)
            ? null
            : championshipOptions
                .FirstOrDefault(o => o.Slug == selectedChampionshipSlug
                    && (!selectedYear.HasValue || o.Year == selectedYear.Value))?.Name;

        var selectedDivisionName = divisionOptions
            .FirstOrDefault(o => o.Slug == selectedDivisionSlug)?.Name;

        var groups = visibleCards
            .GroupBy(c => (c.Year, c.ChampionshipSlug, c.ChampionshipName))
            .OrderByDescending(g => g.Key.Year)
            .ThenBy(g => g.Key.ChampionshipName, StringComparer.OrdinalIgnoreCase)
            .Select(g =>
            {
                var champions = g
                    .OrderBy(c => c.DivisionName, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(c => c.Team.Name, StringComparer.OrdinalIgnoreCase)
                    .ToList();
                return new LeagueChampionGroupPublicDto
                {
                    Year = g.Key.Year,
                    ChampionshipName = g.Key.ChampionshipName,
                    ChampionshipSlug = g.Key.ChampionshipSlug,
                    Title = FormatEditionTitle(g.Key.ChampionshipName, g.Key.Year),
                    ChampionCount = champions.Count,
                    DivisionCount = champions.Select(c => c.DivisionSlug).Distinct().Count(),
                    Champions = champions
                };
            })
            .ToList();

        return new LeagueChampionsPagePublicDto
        {
            LeagueName = league.Name,
            LeagueSlug = league.Slug,
            Filters = new LeagueChampionsFilterPublicDto
            {
                SelectedYear = selectedYear,
                SelectedChampionship = selectedChampionshipName,
                SelectedChampionshipSlug = string.IsNullOrEmpty(selectedChampionshipSlug) ? null : selectedChampionshipSlug,
                SelectedDivision = selectedDivisionName,
                SelectedDivisionSlug = string.IsNullOrEmpty(selectedDivisionSlug) ? null : selectedDivisionSlug,
                Years = years,
                Championships = championshipOptions
                    .Where(o => !selectedYear.HasValue || o.Year == selectedYear.Value)
                    .ToList(),
                Divisions = divisionOptions
            },
            Groups = groups,
            TotalCount = visibleCards.Count
        };
    }

    public static LeagueChampionDetailPublicDto? ComposeDetail(
        League league,
        IReadOnlyList<LeagueChampion> all,
        int year,
        string championshipSlug,
        string divisionSlug,
        Func<Team, TeamPublicDto> mapTeam,
        LeagueChampionCampaignPublicDto? campaign)
    {
        var targetChamp = Normalize(championshipSlug);
        var targetDiv = Normalize(divisionSlug);
        var row = all.FirstOrDefault(c =>
            c.Year == year
            && Normalize(c.ChampionshipName) == targetChamp
            && Normalize(c.DivisionName) == targetDiv);
        if (row == null)
            return null;

        var currentKeys = BuildCurrentKeys(all);
        var card = ToCard(league.Slug, row, mapTeam, currentKeys);
        var photos = ActivePhotos(row)
            .Select(p =>
            {
                var imageUrl = ChampionImageUrls.NormalizeUploadUrl(p.ImageUrl) ?? p.ImageUrl;
                return new LeagueChampionPhotoPublicDto
                {
                    Id = p.Id,
                    ImageUrl = imageUrl,
                    ThumbUrl = ChampionImageUrls.ThumbUrl(imageUrl),
                    Caption = string.IsNullOrWhiteSpace(p.Caption) ? null : p.Caption.Trim(),
                    DisplayOrder = p.DisplayOrder,
                    IsCover = p.IsCover
                };
            })
            .ToList();

        return new LeagueChampionDetailPublicDto
        {
            Id = card.Id,
            LeagueName = league.Name,
            LeagueSlug = league.Slug,
            Team = card.Team,
            Year = card.Year,
            ChampionshipName = card.ChampionshipName,
            ChampionshipSlug = card.ChampionshipSlug,
            DivisionName = card.DivisionName,
            DivisionSlug = card.DivisionSlug,
            WonAt = card.WonAt,
            IsCurrent = card.IsCurrent,
            DetailPath = card.DetailPath,
            TeamPath = $"/ligas/{league.Slug}/{card.Team.Slug}",
            Photos = photos,
            Campaign = campaign
        };
    }

    public static TeamHonoursPublicDto ComposeHonours(
        League league,
        IReadOnlyList<LeagueChampion> all,
        Guid teamId,
        Func<Team, TeamPublicDto> mapTeam)
    {
        var currentKeys = BuildCurrentKeys(all);
        var titles = all
            .Where(c => c.TeamId == teamId)
            .Select(c => ToCard(league.Slug, c, mapTeam, currentKeys))
            .OrderByDescending(c => c.Year)
            .ThenByDescending(c => c.WonAt)
            .ThenBy(c => c.ChampionshipName, StringComparer.OrdinalIgnoreCase)
            .ToList();

        return new TeamHonoursPublicDto
        {
            LeagueSlug = league.Slug,
            TitleCount = titles.Count,
            Titles = titles
        };
    }

    public static LeagueChampionCardPublicDto ToCard(
        string leagueSlug,
        LeagueChampion champion,
        Func<Team, TeamPublicDto> mapTeam,
        IReadOnlySet<string> currentKeys)
    {
        var championshipSlug = Normalize(champion.ChampionshipName);
        var divisionSlug = Normalize(champion.DivisionName);
        var photos = ActivePhotos(champion).ToList();
        var cover = photos.FirstOrDefault(p => p.IsCover) ?? photos.FirstOrDefault();
        var team = mapTeam(champion.Team);

        return new LeagueChampionCardPublicDto
        {
            Id = champion.Id,
            Team = team,
            Year = champion.Year,
            ChampionshipName = champion.ChampionshipName,
            ChampionshipSlug = championshipSlug,
            DivisionName = champion.DivisionName,
            DivisionSlug = divisionSlug,
            SeasonId = champion.SeasonId,
            WonAt = champion.WonAt,
            IsCurrent = currentKeys.Contains(CurrentKey(champion)),
            PhotoCount = photos.Count,
            CoverImageUrl = ChampionImageUrls.NormalizeUploadUrl(cover?.ImageUrl) ?? cover?.ImageUrl,
            CoverThumbUrl = ChampionImageUrls.ThumbUrl(cover?.ImageUrl),
            DetailPath = DetailPath(leagueSlug, champion.Year, championshipSlug, divisionSlug)
        };
    }

    public static string DetailPath(string leagueSlug, int year, string championshipSlug, string divisionSlug)
        => $"/ligas/{leagueSlug}/campeones/{year}/{championshipSlug}/{divisionSlug}";

    public static string Normalize(string? value) => OmitEmpty(SlugHelper.NormalizeSlug(value));

    public static string FormatEditionTitle(string? championshipName, int year)
    {
        var name = (championshipName ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(name))
            return year.ToString();
        // Word-boundary match — keep in sync with PublicWeb.Helpers.ChampionEditionCopy.
        if (System.Text.RegularExpressions.Regex.IsMatch(name, $@"\b{year}\b"))
            return name;
        return $"{name} {year}";
    }

    private static string OmitEmpty(string value) => string.IsNullOrWhiteSpace(value) ? string.Empty : value;

    private static IEnumerable<LeagueChampionPhoto> ActivePhotos(LeagueChampion champion)
        => champion.Photos
            .Where(p => p.DeletedAt == null)
            .OrderBy(p => p.DisplayOrder)
            .ThenBy(p => p.CreatedAt);

    private static HashSet<string> BuildCurrentKeys(IReadOnlyList<LeagueChampion> all)
    {
        return all
            .GroupBy(c => Normalize(c.DivisionName))
            .Select(g => g
                .OrderByDescending(c => c.Year)
                .ThenByDescending(c => c.WonAt)
                .ThenByDescending(c => c.UpdatedAt)
                .First())
            .Select(CurrentKey)
            .ToHashSet(StringComparer.Ordinal);
    }

    private static string CurrentKey(LeagueChampion champion)
        => $"{champion.Year}|{Normalize(champion.ChampionshipName)}|{Normalize(champion.DivisionName)}";
}
