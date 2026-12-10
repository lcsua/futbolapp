using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using PublicWeb.Models.Public;

namespace PublicWeb.Helpers;

public enum LeagueSeasonPhase
{
    Upcoming,
    InProgress,
    Finished,
    FinishedWithChampions
}

public sealed class LeagueNavSection
{
    public string Key { get; init; } = string.Empty;
    public string Label { get; init; } = string.Empty;
    public string Icon { get; init; } = string.Empty;
    public string Href { get; init; } = string.Empty;
    public bool IsChampions { get; init; }
}

public sealed class LeagueNavContext
{
    public LeagueSeasonPhase Phase { get; init; }
    public IReadOnlyList<LeagueNavSection> Sections { get; init; } = Array.Empty<LeagueNavSection>();
    public string DefaultSectionKey { get; init; } = "resumen";
    public SeasonViewModel? Season { get; init; }
    public int? PreferredChampionYear { get; init; }
    public string? PreferredChampionshipSlug { get; init; }
    public string? PreferredChampionshipName { get; init; }
}

/// <summary>
/// Centralizes league public-section order and landing rules from official season
/// state and registered champions. Ready for future sections such as Prode.
/// </summary>
public static class LeagueSectionNavigator
{
    public const string Resumen = "resumen";
    public const string Fixture = "fixture";
    public const string Posiciones = "posiciones";
    public const string Predicciones = "predicciones";
    public const string Resultados = "resultados";
    public const string Campeones = "campeones";
    public const string Informacion = "informacion";
    // Reserved for a future public Prode entry without reshuffling callers.
    public const string Prode = "prode";

    private static readonly (string Key, string Label, string Icon)[] Catalog =
    {
        (Resumen, "Resumen", "home"),
        (Fixture, "Fixture", "calendar"),
        (Posiciones, "Posiciones", "trophy"),
        (Predicciones, "Predicciones", "simulate"),
        (Resultados, "Resultados", "results"),
        (Campeones, "Campeones", "trophy"),
        (Informacion, "Información", "info"),
    };

    private static readonly string[] ActiveOrder =
    {
        Resumen, Fixture, Posiciones, Predicciones, Resultados, Campeones, Informacion
    };

    private static readonly string[] FinishedWithChampionsOrder =
    {
        Campeones, Resumen, Posiciones, Resultados, Fixture, Predicciones, Informacion
    };

    private static readonly Regex YearRegex = new(@"\b(19|20)\d{2}\b", RegexOptions.Compiled);

    public static LeagueSeasonPhase ResolvePhase(bool seasonIsActive, bool hasStarted, bool hasRegisteredChampions)
    {
        if (seasonIsActive)
            return hasStarted ? LeagueSeasonPhase.InProgress : LeagueSeasonPhase.Upcoming;

        return hasRegisteredChampions
            ? LeagueSeasonPhase.FinishedWithChampions
            : LeagueSeasonPhase.Finished;
    }

    public static string DefaultSectionKey(LeagueSeasonPhase phase) => phase switch
    {
        LeagueSeasonPhase.Upcoming => Fixture,
        LeagueSeasonPhase.Finished => Posiciones,
        LeagueSeasonPhase.FinishedWithChampions => Campeones,
        _ => Resumen
    };

    public static IReadOnlyList<string> OrderFor(LeagueSeasonPhase phase)
        => phase == LeagueSeasonPhase.FinishedWithChampions
            ? FinishedWithChampionsOrder
            : ActiveOrder;

    public static bool SeasonHasRegisteredChampions(
        SeasonViewModel? season,
        ChampionsPageViewModel? champions)
    {
        if (season == null || champions == null)
            return false;

        return champions.Groups
            .SelectMany(group => group.Champions)
            .Any(card => MatchesSeason(card, season));
    }

    public static bool MatchesSeason(ChampionCardViewModel card, SeasonViewModel season)
    {
        if (card.SeasonId.HasValue && card.SeasonId.Value == season.Id && season.Id != Guid.Empty)
            return true;

        var years = CandidateSeasonYears(season);
        if (years.Count > 0 && !years.Contains(card.Year))
            return false;

        var seasonSlug = Normalize(season.Name);
        var seasonCore = Normalize(StripYear(season.Name));
        var champSlug = Normalize(card.ChampionshipName);
        if (string.IsNullOrEmpty(champSlug))
            return false;

        return seasonSlug == champSlug
            || seasonCore == champSlug
            || seasonSlug.Contains(champSlug, StringComparison.Ordinal)
            || champSlug.Contains(seasonCore, StringComparison.Ordinal);
    }

    public static (int? Year, string? ChampionshipSlug, string? ChampionshipName) PreferredChampionFilters(
        SeasonViewModel? season,
        ChampionsPageViewModel? champions)
    {
        if (season == null || champions == null)
            return (null, null, null);

        var match = champions.Groups
            .SelectMany(group => group.Champions)
            .Where(card => MatchesSeason(card, season))
            .OrderByDescending(card => card.Year)
            .ThenByDescending(card => card.WonAt)
            .FirstOrDefault();

        if (match == null)
        {
            var year = ResolveSeasonYear(season);
            // Without a year, never emit championship-only filters (ambiguous across editions).
            if (!year.HasValue)
                return (null, null, null);
            return (year, Normalize(StripYear(season.Name)), StripYear(season.Name).Trim());
        }

        return (match.Year, match.ChampionshipSlug, match.ChampionshipName);
    }

    public static bool HasStarted(SeasonGroupedViewModel<StandingsRowViewModel>? standings)
        => standings?.Divisions?.SelectMany(division => division.Data).Any(row => row.Played > 0) == true;

    public static LeagueNavContext Build(
        string leagueSlug,
        SeasonViewModel? season,
        bool hasStarted,
        bool hasRegisteredChampions,
        string? division,
        ChampionsPageViewModel? champions = null)
    {
        var phase = ResolvePhase(season?.IsActive == true, hasStarted, hasRegisteredChampions);
        var preferred = phase == LeagueSeasonPhase.FinishedWithChampions
            ? PreferredChampionFilters(season, champions)
            : (null, null, null);

        var sections = OrderFor(phase)
            .Select(key =>
            {
                var meta = Catalog.First(item => item.Key == key);
                var href = BuildHref(leagueSlug, key, season?.Slug, division, preferred);
                return new LeagueNavSection
                {
                    Key = key,
                    Label = meta.Label,
                    Icon = meta.Icon,
                    Href = href,
                    IsChampions = key == Campeones
                };
            })
            .ToList();

        return new LeagueNavContext
        {
            Phase = phase,
            Sections = sections,
            DefaultSectionKey = DefaultSectionKey(phase),
            Season = season,
            PreferredChampionYear = preferred.Year,
            PreferredChampionshipSlug = preferred.ChampionshipSlug,
            PreferredChampionshipName = preferred.ChampionshipName
        };
    }

    public static string BuildHref(
        string leagueSlug,
        string sectionKey,
        string? seasonSlug,
        string? division,
        (int? Year, string? ChampionshipSlug, string? ChampionshipName) preferredChampions = default)
    {
        if (sectionKey == Campeones)
        {
            var parts = new List<string>();
            if (preferredChampions.Year.HasValue)
                parts.Add("year=" + preferredChampions.Year.Value);
            if (!string.IsNullOrWhiteSpace(preferredChampions.ChampionshipSlug))
                parts.Add("championship=" + Uri.EscapeDataString(preferredChampions.ChampionshipSlug));
            var path = $"~/ligas/{leagueSlug}/campeones";
            return parts.Count == 0 ? path : path + "?" + string.Join("&", parts);
        }

        if (sectionKey == Informacion)
            return LeagueLinks.Section(leagueSlug, Informacion);

        if (sectionKey == Resumen)
        {
            var resumen = LeagueLinks.Section(leagueSlug, "", seasonSlug, division);
            return resumen.Contains('?', StringComparison.Ordinal)
                ? resumen + "&section=resumen"
                : resumen + "?section=resumen";
        }

        return LeagueLinks.Section(leagueSlug, sectionKey, seasonSlug, division);
    }

    public static int? ResolveSeasonYear(SeasonViewModel season)
    {
        // Linked titles store Season.StartDate.Year; prefer that over EndDate for cross-year seasons.
        if (season.StartDate.HasValue)
            return season.StartDate.Value.Year;

        if (season.EndDate.HasValue)
            return season.EndDate.Value.Year;

        var match = YearRegex.Match(season.Name ?? string.Empty);
        if (match.Success && int.TryParse(match.Value, out var year))
            return year;

        return null;
    }

    public static IReadOnlyList<int> CandidateSeasonYears(SeasonViewModel season)
    {
        var years = new List<int>();
        void Add(int? value)
        {
            if (value.HasValue && !years.Contains(value.Value))
                years.Add(value.Value);
        }

        Add(season.StartDate?.Year);
        Add(season.EndDate?.Year);
        Add(ResolveSeasonYear(season));
        return years;
    }

    private static string StripYear(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;
        return YearRegex.Replace(value, " ").Trim();
    }

    private static string Normalize(string? value)
    {
        if (string.IsNullOrWhiteSpace(value))
            return string.Empty;

        var normalized = value.Trim().ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var builder = new StringBuilder(normalized.Length);
        foreach (var c in normalized)
        {
            if (CharUnicodeInfo.GetUnicodeCategory(c) == UnicodeCategory.NonSpacingMark)
                continue;
            if (char.IsLetterOrDigit(c))
                builder.Append(c);
            else if (char.IsWhiteSpace(c) || c is '-' or '_')
                builder.Append('-');
        }

        var slug = Regex.Replace(builder.ToString(), "-+", "-").Trim('-');
        return slug;
    }
}
