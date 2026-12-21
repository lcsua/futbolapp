using FootballManager.Api.Helpers;
using FootballManager.Api.Models.Public;
using FootballManager.Api.Services;
using FootballManager.Application.Predictions;
using FootballManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using FootballManager.Domain.Entities;
using FootballManager.Application.Helpers;
using FootballManager.Application.Standings;
using FootballManager.Application.UseCases.Leagues.AnnualFinals;
using FootballManager.Application.UseCases.Seasons.GetStandings;
using FootballManager.Domain.Enums;

namespace FootballManager.Api.Services.Public;

public class PublicStructuredService
{
    private readonly FootballManagerDbContext _db;
    private readonly IGetStandingsUseCase _getStandingsUseCase;
    private readonly PredictionCache _predictions;
    private readonly RemotePredictionSource _remotePredictions;
    private readonly IConfiguration _configuration;
    private readonly PredictionSnapshotWriter _snapshots;
    private readonly MatchForecastWriter _forecasts;
    private readonly ILogger<PublicStructuredService> _logger;

    public PublicStructuredService(
        FootballManagerDbContext db,
        IGetStandingsUseCase getStandingsUseCase,
        PredictionCache predictions,
        RemotePredictionSource remotePredictions,
        PredictionSnapshotWriter snapshots,
        MatchForecastWriter forecasts,
        IConfiguration configuration,
        ILogger<PublicStructuredService> logger)
    {
        _db = db;
        _getStandingsUseCase = getStandingsUseCase;
        _predictions = predictions;
        _remotePredictions = remotePredictions;
        _snapshots = snapshots;
        _forecasts = forecasts;
        _configuration = configuration;
        _logger = logger;
    }

    private async Task<League?> GetLeagueIfPublicAsync(string leagueSlug, CancellationToken cancellationToken)
    {
        return await _db.Leagues
            .FirstOrDefaultAsync(l => l.Slug == leagueSlug && l.IsPublic, cancellationToken);
    }

    private async Task<Season?> ResolveSeasonAsync(Guid leagueId, string seasonSlug, CancellationToken cancellationToken)
    {
        var seasons = await _db.Set<Season>()
            .Where(s => s.LeagueId == leagueId && s.IsPublic)
            .ToListAsync(cancellationToken);

        var targetSlug = SlugHelper.NormalizeSlug(seasonSlug);
        return seasons.FirstOrDefault(s => SlugHelper.NormalizeSlug(s.Name) == targetSlug);
    }

    private async Task<Division?> ResolveDivisionAsync(Guid leagueId, string divisionSlug, CancellationToken cancellationToken)
    {
        var divisions = await _db.Set<Division>()
            .Where(d => d.LeagueId == leagueId)
            .ToListAsync(cancellationToken);

        var targetSlug = SlugHelper.NormalizeSlug(divisionSlug);
        return divisions.FirstOrDefault(d => SlugHelper.NormalizeSlug(d.Name) == targetSlug);
    }

    private async Task<Team?> ResolveTeamAsync(Guid leagueId, string teamSlug, CancellationToken cancellationToken)
    {
        var targetSlug = SoftNormalizeTeamSlug(teamSlug);
        if (string.IsNullOrWhiteSpace(targetSlug)) return null;

        var bySlug = await _db.Teams
            .AsNoTracking()
            .Include(t => t.Club)
            .FirstOrDefaultAsync(t => t.LeagueId == leagueId && t.Slug == targetSlug, cancellationToken);
        if (bySlug != null) return bySlug;

        // Fallback for older links that used NormalizeSlug(Name) instead of persisted Team.Slug
        var teams = await _db.Teams
            .AsNoTracking()
            .Include(t => t.Club)
            .Where(t => t.LeagueId == leagueId)
            .ToListAsync(cancellationToken);

        return teams.FirstOrDefault(t =>
            SoftNormalizeTeamSlug(t.Slug) == targetSlug ||
            SoftNormalizeTeamSlug(t.Name) == targetSlug ||
            SoftNormalizeTeamSlug(t.DisplayName) == targetSlug);
    }

    private static string SoftNormalizeTeamSlug(string? value) => SlugHelper.NormalizeSlug(value);

    private static TeamPublicDto MapTeamDto(Team? team, string? leagueSlug = null)
    {
        if (team == null)
        {
            return new TeamPublicDto();
        }

        var logo = team.EffectiveLogoUrl;
        return new TeamPublicDto
        {
            Id = team.Id,
            Name = team.CompetitionName,
            Slug = string.IsNullOrWhiteSpace(team.Slug) ? SoftNormalizeTeamSlug(team.CompetitionName) : team.Slug,
            ShortName = string.IsNullOrWhiteSpace(team.ShortName)
                ? team.CompetitionName.Substring(0, Math.Min(team.CompetitionName.Length, 3)).ToUpperInvariant()
                : team.ShortName,
            LogoUrl = string.IsNullOrWhiteSpace(logo) ? null : logo,
            LogoThumbUrl = LogoThumbnailService.DeriveThumbUrl(logo)
        };
    }

    private async Task<Dictionary<Guid, Team>> GetLeagueTeamsMapAsync(Guid leagueId, CancellationToken cancellationToken)
    {
        return await _db.Teams
            .AsNoTracking()
            .Include(t => t.Club)
            .Where(t => t.LeagueId == leagueId)
            .ToDictionaryAsync(t => t.Id, cancellationToken);
    }

    public async Task<List<LeaguePublicDto>> GetPublicLeaguesAsync(CancellationToken cancellationToken = default)
    {
        return await _db.Leagues
            .AsNoTracking()
            .Where(l => l.IsPublic && l.IsActive)
            .OrderBy(l => l.Name)
            .Select(l => new LeaguePublicDto
            {
                Id = l.Id,
                Name = l.Name,
                Slug = l.Slug,
                Country = l.Country ?? string.Empty,
                Description = l.Description ?? string.Empty,
                LogoUrl = string.IsNullOrWhiteSpace(l.LogoUrl) ? null : l.LogoUrl,
                PrimaryColor = string.IsNullOrWhiteSpace(l.PrimaryColor) ? null : l.PrimaryColor,
                FontKey = string.IsNullOrWhiteSpace(l.FontKey) ? null : l.FontKey,
                HeroImageUrl = string.IsNullOrWhiteSpace(l.HeroImageUrl) ? null : l.HeroImageUrl,
                TeamHeroImageUrl = string.IsNullOrWhiteSpace(l.TeamHeroImageUrl) ? null : l.TeamHeroImageUrl,
                FacebookUrl = l.FacebookUrl,
                InstagramUrl = l.InstagramUrl,
                YouTubeUrl = l.YouTubeUrl,
                TikTokUrl = l.TikTokUrl,
                HasAnnualFinal = l.HasAnnualFinal
            })
            .ToListAsync(cancellationToken);
    }

    /// <summary>
    /// Lightweight payload for public-web sitemap generation (public + active leagues and their teams).
    /// </summary>
    public async Task<SitemapPublicDto> GetSitemapAsync(CancellationToken cancellationToken = default)
    {
        var leagues = await _db.Leagues
            .AsNoTracking()
            .Where(l => l.IsPublic && l.IsActive)
            .OrderBy(l => l.Name)
            .Select(l => new
            {
                l.Id,
                l.Slug,
                l.UpdatedAt
            })
            .ToListAsync(cancellationToken);

        var leagueIds = leagues.Select(l => l.Id).ToList();
        var teams = await _db.Teams
            .AsNoTracking()
            .Where(t => leagueIds.Contains(t.LeagueId) && t.Slug != null && t.Slug != "")
            .Select(t => new
            {
                t.LeagueId,
                t.Slug,
                t.UpdatedAt
            })
            .ToListAsync(cancellationToken);

        var teamsByLeague = teams
            .GroupBy(t => t.LeagueId)
            .ToDictionary(g => g.Key, g => g
                .GroupBy(x => x.Slug, StringComparer.OrdinalIgnoreCase)
                .Select(gg => gg.OrderByDescending(x => x.UpdatedAt).First())
                .OrderBy(x => x.Slug)
                .ToList());

        var champions = await _db.LeagueChampions
            .AsNoTracking()
            .Where(c => leagueIds.Contains(c.LeagueId) && c.DeletedAt == null)
            .Select(c => new
            {
                c.LeagueId,
                c.Year,
                c.ChampionshipName,
                c.DivisionName,
                c.UpdatedAt,
                c.WonAt
            })
            .ToListAsync(cancellationToken);

        var championsByLeague = champions
            .GroupBy(c => c.LeagueId)
            .ToDictionary(
                g => g.Key,
                g => g
                    .Select(c => new SitemapChampionDto
                    {
                        Year = c.Year,
                        ChampionshipSlug = PublicChampionsComposer.Normalize(c.ChampionshipName),
                        DivisionSlug = PublicChampionsComposer.Normalize(c.DivisionName),
                        UpdatedAtUtc = c.UpdatedAt == default
                            ? (c.WonAt.HasValue ? c.WonAt.Value.ToDateTime(TimeOnly.MinValue) : null)
                            : c.UpdatedAt
                    })
                    .Where(c => !string.IsNullOrWhiteSpace(c.ChampionshipSlug) && !string.IsNullOrWhiteSpace(c.DivisionSlug))
                    .GroupBy(c => $"{c.Year}|{c.ChampionshipSlug}|{c.DivisionSlug}", StringComparer.OrdinalIgnoreCase)
                    .Select(gg => gg.OrderByDescending(x => x.UpdatedAtUtc).First())
                    .OrderByDescending(c => c.Year)
                    .ThenBy(c => c.ChampionshipSlug, StringComparer.OrdinalIgnoreCase)
                    .ThenBy(c => c.DivisionSlug, StringComparer.OrdinalIgnoreCase)
                    .ToList());

        var fixtures = await _db.Set<Fixture>()
            .AsNoTracking()
            .Where(f => leagueIds.Contains(f.LeagueId) &&
                        f.Season.IsActive &&
                        (f.Status == Domain.Enums.MatchStatus.COMPLETED ||
                         f.Status == Domain.Enums.MatchStatus.PLAYED ||
                         f.Status == Domain.Enums.MatchStatus.SUSPENDED))
            .Select(f => new
            {
                f.UpdatedAt,
                HomeSlug = f.HomeTeamDivisionSeason.Team.Slug,
                HomeName = f.HomeTeamDivisionSeason.Team.Name,
                AwaySlug = f.AwayTeamDivisionSeason.Team.Slug,
                AwayName = f.AwayTeamDivisionSeason.Team.Name,
                SeasonName = f.Season.Name
            })
            .ToListAsync(cancellationToken);

        var matchDtos = fixtures
            .Select(f =>
            {
                var home = string.IsNullOrWhiteSpace(f.HomeSlug) ? f.HomeName : f.HomeSlug;
                var away = string.IsNullOrWhiteSpace(f.AwaySlug) ? f.AwayName : f.AwaySlug;
                return new SitemapMatchDto
                {
                    Slug = SlugGenerator.GenerateMatchSlug(home, away, f.SeasonName),
                    UpdatedAtUtc = f.UpdatedAt == default ? null : f.UpdatedAt
                };
            })
            .Where(m => !string.IsNullOrWhiteSpace(m.Slug))
            .GroupBy(m => m.Slug, StringComparer.OrdinalIgnoreCase)
            .Select(g => g.OrderByDescending(x => x.UpdatedAtUtc).First())
            .ToList();

        return new SitemapPublicDto
        {
            GeneratedAtUtc = DateTime.UtcNow,
            Leagues = leagues.Select(l => new SitemapLeagueDto
            {
                Slug = l.Slug,
                UpdatedAtUtc = l.UpdatedAt == default ? null : l.UpdatedAt,
                Teams = teamsByLeague.TryGetValue(l.Id, out var leagueTeams)
                    ? leagueTeams.Select(t => new SitemapTeamDto
                    {
                        Slug = t.Slug,
                        UpdatedAtUtc = t.UpdatedAt == default ? null : t.UpdatedAt
                    }).ToList()
                    : new List<SitemapTeamDto>(),
                Champions = championsByLeague.TryGetValue(l.Id, out var leagueChampions)
                    ? leagueChampions
                    : new List<SitemapChampionDto>()
            }).ToList(),
            Matches = matchDtos
        };
    }

    public async Task<LeaguePublicDto?> GetLeagueSummaryAsync(string leagueSlug, CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueIfPublicAsync(leagueSlug, cancellationToken);
        if (league == null) return null;

        return MapLeague(league);
    }

    public async Task<TeamSummaryPublicDto?> GetTeamSummaryAsync(
        string leagueSlug,
        string teamSlug,
        string? seasonSlug = null,
        int nextPage = 1,
        int resultsPage = 1,
        int pageSize = 5,
        CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueIfPublicAsync(leagueSlug, cancellationToken);
        if (league == null) return null;

        var season = await GetTargetSeasonAsync(league.Id, seasonSlug, cancellationToken);
        if (season == null) return null;

        var team = await ResolveTeamAsync(league.Id, teamSlug, cancellationToken);
        if (team == null) return null;

        pageSize = Math.Clamp(pageSize, 1, 20);
        nextPage = Math.Max(1, nextPage);
        resultsPage = Math.Max(1, resultsPage);

        var response = new TeamSummaryPublicDto
        {
            Team = MapTeamDto(team),
            League = MapLeague(league),
            Season = new SeasonPublicDto
            {
                Id = season.Id,
                Name = season.Name,
                Slug = SlugHelper.NormalizeSlug(season.Name),
                StartDate = season.StartDate,
                EndDate = season.EndDate,
                IsActive = season.IsActive
            },
            PageSize = pageSize,
            NextMatchesPage = nextPage,
            LastResultsPage = resultsPage
        };

        response.ActiveSeasons.Add(response.Season);

        var fixtures = await _db.Set<Fixture>()
            .Include(f => f.HomeTeamDivisionSeason).ThenInclude(td => td.Team).ThenInclude(t => t.Club)
            .Include(f => f.AwayTeamDivisionSeason).ThenInclude(td => td.Team).ThenInclude(t => t.Club)
            .Include(f => f.Result)
            .Include(f => f.DivisionSeason).ThenInclude(ds => ds.Division)
            .Include(f => f.Field)
            .Where(f => f.DivisionSeason!.SeasonId == season.Id &&
                       (f.HomeTeamDivisionSeason.TeamId == team.Id || f.AwayTeamDivisionSeason.TeamId == team.Id))
            .OrderBy(f => f.MatchDate).ThenBy(f => f.StartTime)
            .ToListAsync(cancellationToken);

        var today = DateOnly.FromDateTime(DateTime.UtcNow);
        var upcomingAll = fixtures
            .Where(f => !IsClosedForUpcoming(f.Status) &&
                        (f.MatchDate == null || f.MatchDate >= today))
            .ToList();
        var recentAll = fixtures
            .Where(f => CountsAsPublishedResult(f.Status))
            .OrderByDescending(f => f.MatchDate)
            .ThenByDescending(f => f.StartTime)
            .ToList();

        response.NextMatchesTotal = upcomingAll.Count;
        response.LastResultsTotal = recentAll.Count;

        var nextPages = Math.Max(1, (int)Math.Ceiling(response.NextMatchesTotal / (double)pageSize));
        var resultsPages = Math.Max(1, (int)Math.Ceiling(response.LastResultsTotal / (double)pageSize));
        response.NextMatchesPage = Math.Min(nextPage, nextPages);
        response.LastResultsPage = Math.Min(resultsPage, resultsPages);

        var upcoming = upcomingAll
            .Skip((response.NextMatchesPage - 1) * pageSize)
            .Take(pageSize)
            .ToList();
        var recent = recentAll
            .Skip((response.LastResultsPage - 1) * pageSize)
            .Take(pageSize)
            .ToList();

        // Include crest URLs so V2 team Resumen/Partidos can render TeamBadge logos.
        response.NextMatches = upcoming.Select(f => MapToMatchDto(f, league.Slug, includeLogos: true, seasonSlug: SlugHelper.NormalizeSlug(season.Name))).ToList();
        response.LastResults = recent.Select(f => MapToMatchDto(f, league.Slug, includeLogos: true, seasonSlug: SlugHelper.NormalizeSlug(season.Name))).ToList();

        var standingsReq = new GetStandingsRequest { LeagueId = league.Id, SeasonId = season.Id, IsPublic = true };
        var standingsRes = await _getStandingsUseCase.ExecuteAsync(standingsReq, cancellationToken);
        foreach (var division in standingsRes.Divisions)
        {
            var row = division.Standings.FirstOrDefault(s => s.TeamId == team.Id);
            if (row == null) continue;

            response.Standing = new StandingSummaryDto
            {
                Position = row.Position,
                Played = row.Played,
                Points = row.Points,
                Wins = row.Wins,
                Draws = row.Draws,
                Losses = row.Losses,
                GoalsFor = row.GoalsFor,
                GoalsAgainst = row.GoalsAgainst,
                DivisionName = division.DivisionName
            };
            break;
        }

        var resultFixtureIds = fixtures
            .Where(f => CountsAsPublishedResult(f.Status))
            .Select(f => f.Id)
            .ToList();
        if (resultFixtureIds.Count > 0)
        {
            var goalRows = await _db.Set<MatchIncident>()
                .AsNoTracking()
                .Where(i =>
                    i.TeamId == team.Id &&
                    i.IncidentType == MatchIncidentType.Goal &&
                    resultFixtureIds.Contains(i.FixtureId))
                .Select(i => new
                {
                    i.PlayerId,
                    i.PlayerName,
                    Nickname = i.Player != null ? i.Player.Nickname : null,
                    FirstName = i.Player != null ? i.Player.FirstName : null,
                    LastName = i.Player != null ? i.Player.LastName : null,
                    PhotoUrl = i.Player != null ? i.Player.PhotoUrl : null
                })
                .ToListAsync(cancellationToken);

            var photos = goalRows
                .Where(g => g.PlayerId.HasValue)
                .GroupBy(g => g.PlayerId!.Value)
                .ToDictionary(
                    g => g.Key,
                    g => g.Select(row => row.PhotoUrl).FirstOrDefault(url => !string.IsNullOrWhiteSpace(url)));

            response.Scorers = GoalScorerAggregator
                .Aggregate(goalRows.Select(g => (
                    g.PlayerId,
                    GoalScorerAggregator.ResolveDisplayName(g.PlayerName, g.Nickname, g.FirstName, g.LastName))))
                .Select(s => new TeamScorerPublicDto
                {
                    PlayerId = s.PlayerId,
                    PlayerName = s.PlayerName,
                    Goals = s.Goals,
                    PhotoUrl = s.PlayerId.HasValue && photos.TryGetValue(s.PlayerId.Value, out var photo)
                        ? photo
                        : null
                })
                .ToList();
        }

        return response;
    }

    public async Task<DivisionSummaryPublicDto?> GetDivisionSummaryAsync(string leagueSlug, string seasonSlug, string divisionSlug, CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueIfPublicAsync(leagueSlug, cancellationToken);
        if (league == null) return null;

        var season = await ResolveSeasonAsync(league.Id, seasonSlug, cancellationToken);
        if (season == null) return null;

        var division = await ResolveDivisionAsync(league.Id, divisionSlug, cancellationToken);
        if (division == null) return null;

        var summary = new DivisionSummaryPublicDto
        {
            Division = new DivisionPublicDto
            {
                Id = division.Id,
                Name = division.Name,
                Slug = divisionSlug
            }
        };

        var teamsMap = await GetLeagueTeamsMapAsync(league.Id, cancellationToken);
        var standingsReq = new GetStandingsRequest { LeagueId = league.Id, SeasonId = season.Id, IsPublic = true };
        var standingsRes = await _getStandingsUseCase.ExecuteAsync(standingsReq, cancellationToken);
        
        var divisionStandings = standingsRes.Divisions.FirstOrDefault(d => d.DivisionId == division.Id);
        if (divisionStandings != null)
        {
            var divisionSeasonId = await _db.Set<DivisionSeason>()
                .AsNoTracking()
                .Where(ds => ds.SeasonId == season.Id && ds.DivisionId == division.Id)
                .Select(ds => ds.Id)
                .FirstOrDefaultAsync(cancellationToken);
            var pending = await LoadPendingByDivisionAsync(season.Id, cancellationToken);
            pending.TryGetValue(divisionSeasonId, out var pendingByTeam);
            summary.Standings = MapStandings(divisionStandings.Standings, teamsMap, pendingByTeam);
        }

        return summary;
    }


    private static TeamPublicDto MapStandingTeam(Guid teamId, string teamName, Dictionary<Guid, Team> teamsMap)
    {
        if (teamsMap.TryGetValue(teamId, out var team))
            return MapTeamDto(team);

        return new TeamPublicDto
        {
            Id = teamId,
            Name = teamName,
            Slug = SoftNormalizeTeamSlug(teamName)
        };
    }
    public async Task<List<MatchPublicDto>> GetDivisionResultsAsync(string leagueSlug, string seasonSlug, string divisionSlug, CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueIfPublicAsync(leagueSlug, cancellationToken);
        if (league == null) return new List<MatchPublicDto>();

        var season = await ResolveSeasonAsync(league.Id, seasonSlug, cancellationToken);
        if (season == null) return new List<MatchPublicDto>();

        var division = await ResolveDivisionAsync(league.Id, divisionSlug, cancellationToken);
        if (division == null) return new List<MatchPublicDto>();

        var divSeason = await _db.Set<DivisionSeason>().FirstOrDefaultAsync(ds => ds.SeasonId == season.Id && ds.DivisionId == division.Id, cancellationToken);
        if (divSeason == null) return new List<MatchPublicDto>();

        var fixtures = await _db.Set<Fixture>()
            .Include(f => f.HomeTeamDivisionSeason).ThenInclude(td => td.Team).ThenInclude(t => t.Club)
            .Include(f => f.AwayTeamDivisionSeason).ThenInclude(td => td.Team).ThenInclude(t => t.Club)
            .Include(f => f.Result)
            .Include(f => f.Field)
            .Where(f => (f.DivisionSeasonId == divSeason.Id ||
                         f.HomeTeamDivisionSeason.DivisionSeasonId == divSeason.Id ||
                         f.AwayTeamDivisionSeason.DivisionSeasonId == divSeason.Id) &&
                        (f.Status == Domain.Enums.MatchStatus.COMPLETED ||
                         f.Status == Domain.Enums.MatchStatus.PLAYED ||
                         f.Status == Domain.Enums.MatchStatus.SUSPENDED))
            .OrderByDescending(f => f.MatchDate).ThenByDescending(f => f.StartTime)
            .Take(50)
            .ToListAsync(cancellationToken);

        return fixtures.Select(f => MapToMatchDto(f, league.Slug, seasonSlug: SlugHelper.NormalizeSlug(season.Name))).ToList();
    }

    public async Task<List<MatchPublicDto>> GetDivisionMatchesAsync(string leagueSlug, string seasonSlug, string divisionSlug, CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueIfPublicAsync(leagueSlug, cancellationToken);
        if (league == null) return new List<MatchPublicDto>();

        var season = await ResolveSeasonAsync(league.Id, seasonSlug, cancellationToken);
        if (season == null) return new List<MatchPublicDto>();

        var division = await ResolveDivisionAsync(league.Id, divisionSlug, cancellationToken);
        if (division == null) return new List<MatchPublicDto>();

        var divSeason = await _db.Set<DivisionSeason>().FirstOrDefaultAsync(ds => ds.SeasonId == season.Id && ds.DivisionId == division.Id, cancellationToken);
        if (divSeason == null) return new List<MatchPublicDto>();

        var fixtures = await _db.Set<Fixture>()
            .Include(f => f.HomeTeamDivisionSeason).ThenInclude(td => td.Team).ThenInclude(t => t.Club)
            .Include(f => f.AwayTeamDivisionSeason).ThenInclude(td => td.Team).ThenInclude(t => t.Club)
            .Include(f => f.Field)
            .Where(f => (f.DivisionSeasonId == divSeason.Id ||
                         f.HomeTeamDivisionSeason.DivisionSeasonId == divSeason.Id ||
                         f.AwayTeamDivisionSeason.DivisionSeasonId == divSeason.Id) &&
                        f.Status != Domain.Enums.MatchStatus.COMPLETED &&
                        f.Status != Domain.Enums.MatchStatus.PLAYED &&
                        f.Status != Domain.Enums.MatchStatus.SUSPENDED &&
                        f.Status != Domain.Enums.MatchStatus.CANCELLED)
            .OrderBy(f => f.MatchDate).ThenBy(f => f.StartTime)
            .Take(50)
            .ToListAsync(cancellationToken);

        return fixtures.Select(f => MapToMatchDto(f, league.Slug, seasonSlug: SlugHelper.NormalizeSlug(season.Name))).ToList();
    }

    private static bool BelongsToDivisionSeason(Fixture f, Guid divisionSeasonId) =>
        f.DivisionSeasonId == divisionSeasonId
        || f.HomeTeamDivisionSeason?.DivisionSeasonId == divisionSeasonId
        || f.AwayTeamDivisionSeason?.DivisionSeasonId == divisionSeasonId;

    private MatchPublicDto MapToMatchDto(Fixture match, string? leagueSlug = null, bool includeLogos = true, string? seasonSlug = null)
    {
        var homeTeam = match.HomeTeamDivisionSeason?.Team;
        var awayTeam = match.AwayTeamDivisionSeason?.Team;

        var home = homeTeam != null
            ? MapTeamDto(homeTeam)
            : new TeamPublicDto { Name = "Local", Slug = "local" };
        var away = awayTeam != null
            ? MapTeamDto(awayTeam)
            : new TeamPublicDto { Name = "Visitante", Slug = "visitante" };

        if (!includeLogos)
        {
            home.LogoUrl = null;
            home.LogoThumbUrl = null;
            away.LogoUrl = null;
            away.LogoThumbUrl = null;
        }

        var resolvedSeason = !string.IsNullOrWhiteSpace(seasonSlug)
            ? seasonSlug
            : SlugHelper.NormalizeSlug(match.Season?.Name);

        return new MatchPublicDto
        {
            Id = match.Id,
            Status = match.Status.ToString(),
            HomeScore = match.Result?.HomeTeamGoals,
            AwayScore = match.Result?.AwayTeamGoals,
            LeagueSlug = leagueSlug,
            SeasonSlug = resolvedSeason,
            HomeTeam = home,
            AwayTeam = away,
            RoundNumber = match.RoundNumber,
            Kickoff = DateTime.TryParse(match.MatchDate?.ToString("yyyy-MM-dd") + " " + match.StartTime?.ToString("HH:mm"), out var dt) ? dt : default,
            FieldName = string.IsNullOrWhiteSpace(match.Field?.Name) ? null : match.Field.Name.Trim(),
            DivisionName = string.IsNullOrWhiteSpace(match.DivisionSeason?.Division?.Name)
                ? null
                : match.DivisionSeason.Division.Name.Trim()
        };
    }

    /// <summary>Shown in Resultados (and team last results): finished or suspended.</summary>
    private static bool CountsAsPublishedResult(Domain.Enums.MatchStatus status) =>
        status is Domain.Enums.MatchStatus.COMPLETED
            or Domain.Enums.MatchStatus.PLAYED
            or Domain.Enums.MatchStatus.SUSPENDED;

    /// <summary>No longer listed under Próximos / Fixture open rounds.</summary>
    private static bool IsClosedForUpcoming(Domain.Enums.MatchStatus status) =>
        status is Domain.Enums.MatchStatus.COMPLETED
            or Domain.Enums.MatchStatus.PLAYED
            or Domain.Enums.MatchStatus.SUSPENDED
            or Domain.Enums.MatchStatus.CANCELLED;

    private static int? ResolveDefaultOpenRound(IReadOnlyList<int> openRoundsAscending, int lastSettledRound)
    {
        if (openRoundsAscending.Count == 0)
            return null;

        if (lastSettledRound <= 0)
            return openRoundsAscending[0];

        var next = openRoundsAscending.FirstOrDefault(r => r > lastSettledRound);
        return next > 0 ? next : openRoundsAscending[0];
    }

    public async Task<List<SeasonPublicDto>> GetLeagueMetaAsync(string leagueSlug, CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueIfPublicAsync(leagueSlug, cancellationToken);
        if (league == null) return new();

        var seasons = await _db.Set<Season>()
            .Include(s => s.DivisionSeasons)
            .ThenInclude(ds => ds.Division)
            .Where(s => s.LeagueId == league.Id && s.IsPublic)
            .OrderByDescending(s => s.IsActive)
            .ThenByDescending(s => s.EndDate)
            .ToListAsync(cancellationToken);

        return seasons.Select(s => new SeasonPublicDto
        {
            Id = s.Id,
            Name = s.Name,
            Slug = SlugHelper.NormalizeSlug(s.Name),
            StartDate = s.StartDate,
            EndDate = s.EndDate,
            IsActive = s.IsActive,
            Divisions = s.DivisionSeasons.Select(ds => new DivisionPublicDto
            {
                Id = ds.Division.Id,
                Name = ds.Division.Name,
                Slug = SlugHelper.NormalizeSlug(ds.Division.Name)
            }).OrderBy(d => d.Name).ToList()
        }).ToList();
    }

    private async Task<Season?> GetTargetSeasonAsync(Guid leagueId, string? seasonSlug, CancellationToken cancellationToken)
    {
        var seasons = await _db.Set<Season>()
            .Where(s => s.LeagueId == leagueId && s.IsPublic)
            .ToListAsync(cancellationToken);

        if (seasons.Count == 0) return null;

        if (!string.IsNullOrWhiteSpace(seasonSlug))
        {
            var targetSlug = SlugHelper.NormalizeSlug(seasonSlug);
            var season = seasons.FirstOrDefault(s => SlugHelper.NormalizeSlug(s.Name) == targetSlug);
            if (season != null) return season;
        }

        return seasons.OrderByDescending(s => s.IsActive).ThenByDescending(s => s.EndDate).First();
    }

    public async Task<SeasonGroupedDto<StandingsRowPublicDto>?> GetLeagueStandingsAsync(string leagueSlug, string? seasonSlug, string? divisionSlug = null, CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueIfPublicAsync(leagueSlug, cancellationToken);
        if (league == null) return null;

        var season = await GetTargetSeasonAsync(league.Id, seasonSlug, cancellationToken);
        if (season == null) return null;

        var result = new SeasonGroupedDto<StandingsRowPublicDto>
        {
            SeasonName = season.Name,
            SeasonSlug = SlugHelper.NormalizeSlug(season.Name)
        };

        var divSeasonsQuery = _db.Set<DivisionSeason>()
            .Include(ds => ds.Division)
            .Where(ds => ds.SeasonId == season.Id);

        var divSeasons = await divSeasonsQuery.ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(divisionSlug) && divisionSlug.ToLowerInvariant() != "all")
        {
            var targetDivSlug = SlugHelper.NormalizeSlug(divisionSlug);
            divSeasons = divSeasons.Where(ds => SlugHelper.NormalizeSlug(ds.Division.Name) == targetDivSlug).ToList();
        }

        var teamsMap = await GetLeagueTeamsMapAsync(league.Id, cancellationToken);
        var standingsReq = new GetStandingsRequest { LeagueId = league.Id, SeasonId = season.Id, IsPublic = true };
        var standingsRes = await _getStandingsUseCase.ExecuteAsync(standingsReq, cancellationToken);
        var pending = await LoadPendingByDivisionAsync(season.Id, cancellationToken);

        foreach (var ds in divSeasons.OrderBy(x => x.Division.Name))
        {
            var group = new DivisionGroupDto<StandingsRowPublicDto>
            {
                DivisionName = ds.Division.Name,
                DivisionSlug = SlugHelper.NormalizeSlug(ds.Division.Name)
            };

            var divisionStandings = standingsRes.Divisions.FirstOrDefault(d => d.DivisionId == ds.DivisionId);
            if (divisionStandings != null)
            {
                pending.TryGetValue(ds.Id, out var pendingByTeam);
                group.Data = MapStandings(divisionStandings.Standings, teamsMap, pendingByTeam);
            }

            result.Divisions.Add(group);
        }

        return result;
    }

    public async Task<SimulatorPublicDto?> GetSimulatorAsync(string leagueSlug, string? seasonSlug, string? divisionSlug = null, CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueIfPublicAsync(leagueSlug, cancellationToken);
        if (league == null) return null;

        var season = await GetTargetSeasonAsync(league.Id, seasonSlug, cancellationToken);
        if (season == null)
        {
            return new SimulatorPublicDto
            {
                Supported = false,
                Limitation = "No hay un campeonato público para simular."
            };
        }

        var divSeasons = await _db.Set<DivisionSeason>()
            .AsNoTracking()
            .Include(ds => ds.Division)
            .Include(ds => ds.TeamAssignments).ThenInclude(ta => ta.Team).ThenInclude(t => t.Club)
            .Where(ds => ds.SeasonId == season.Id)
            .ToListAsync(cancellationToken);

        var fixtures = await _db.Set<Fixture>()
            .AsNoTracking()
            .Include(f => f.HomeTeamDivisionSeason).ThenInclude(td => td.Team).ThenInclude(t => t.Club)
            .Include(f => f.AwayTeamDivisionSeason).ThenInclude(td => td.Team).ThenInclude(t => t.Club)
            .Include(f => f.Result)
            .Where(f => f.SeasonId == season.Id)
            .ToListAsync(cancellationToken);

        var teams = new Dictionary<Guid, TeamPublicDto>();
        void Remember(Team? team)
        {
            if (team == null || teams.ContainsKey(team.Id))
                return;
            teams[team.Id] = MapTeamDto(team);
        }

        foreach (var division in divSeasons)
        {
            foreach (var assignment in division.TeamAssignments)
                Remember(assignment.Team);
        }

        foreach (var fixture in fixtures)
        {
            Remember(fixture.HomeTeamDivisionSeason?.Team);
            Remember(fixture.AwayTeamDivisionSeason?.Team);
        }

        var standings = await _getStandingsUseCase.ExecuteAsync(
            new GetStandingsRequest { LeagueId = league.Id, SeasonId = season.Id, IsPublic = true },
            cancellationToken);

        return SimulatorComposer.Compose(
            season.Name,
            SlugHelper.NormalizeSlug(season.Name),
            divisionSlug,
            divSeasons.Select(ds => new SimulatorDivisionInput(
                ds.Id,
                ds.DivisionId,
                ds.Division.Name,
                ds.TeamAssignments.Select(ta => ta.TeamId).ToList())).ToList(),
            standings.Divisions,
            fixtures.Select(fixture => new SimulatorFixtureInput(
                fixture.Id,
                fixture.RoundNumber,
                KickoffOf(fixture),
                fixture.Status.ToString(),
                fixture.Result != null,
                fixture.DivisionSeasonId,
                fixture.HomeTeamDivisionSeason?.TeamId ?? Guid.Empty,
                fixture.HomeTeamDivisionSeason?.DivisionSeasonId ?? Guid.Empty,
                fixture.AwayTeamDivisionSeason?.TeamId ?? Guid.Empty,
                fixture.AwayTeamDivisionSeason?.DivisionSeasonId ?? Guid.Empty)).ToList(),
            teams);
    }

    public async Task<PredictionsPublicDto?> GetPredictionsAsync(
        string leagueSlug,
        string? seasonSlug,
        string? divisionSlug = null,
        CancellationToken cancellationToken = default)
    {
        if (!string.IsNullOrWhiteSpace(_configuration["Predictions:SourceBaseUrl"]))
            return await _remotePredictions.GetAsync(leagueSlug, seasonSlug, divisionSlug, cancellationToken);

        var league = await GetLeagueIfPublicAsync(leagueSlug, cancellationToken);
        if (league == null) return null;

        var season = await GetTargetSeasonAsync(league.Id, seasonSlug, cancellationToken);
        if (season == null)
        {
            return new PredictionsPublicDto
            {
                GeneratedAtUtc = DateTime.UtcNow,
                Warning = "No hay un campeonato público para estimar."
            };
        }

        var divSeasons = await _db.Set<DivisionSeason>()
            .AsNoTracking()
            .Include(ds => ds.Division)
            .Include(ds => ds.TeamAssignments).ThenInclude(ta => ta.Team).ThenInclude(t => t.Club)
            .Where(ds => ds.SeasonId == season.Id)
            .ToListAsync(cancellationToken);

        var fixtures = await _db.Set<Fixture>()
            .AsNoTracking()
            .Include(f => f.HomeTeamDivisionSeason).ThenInclude(td => td.Team).ThenInclude(t => t.Club)
            .Include(f => f.AwayTeamDivisionSeason).ThenInclude(td => td.Team).ThenInclude(t => t.Club)
            .Include(f => f.Result)
            .Where(f => f.SeasonId == season.Id)
            .ToListAsync(cancellationToken);

        var teams = new Dictionary<Guid, TeamPublicDto>();
        void Remember(Team? team)
        {
            if (team == null || teams.ContainsKey(team.Id))
                return;
            teams[team.Id] = MapTeamDto(team);
        }

        foreach (var division in divSeasons)
        {
            foreach (var assignment in division.TeamAssignments)
                Remember(assignment.Team);
        }

        foreach (var fixture in fixtures)
        {
            Remember(fixture.HomeTeamDivisionSeason?.Team);
            Remember(fixture.AwayTeamDivisionSeason?.Team);
        }

        var sources = fixtures.Select(fixture => new PredictionSourceFixture(
            fixture.Id,
            fixture.RoundNumber,
            KickoffOf(fixture),
            fixture.Status.ToString(),
            fixture.Result != null,
            fixture.Result?.HomeTeamGoals,
            fixture.Result?.AwayTeamGoals,
            fixture.DivisionSeasonId,
            fixture.HomeTeamDivisionSeason?.TeamId ?? Guid.Empty,
            fixture.HomeTeamDivisionSeason?.Team?.Name ?? "Local",
            fixture.HomeTeamDivisionSeason?.DivisionSeasonId ?? Guid.Empty,
            fixture.AwayTeamDivisionSeason?.TeamId ?? Guid.Empty,
            fixture.AwayTeamDivisionSeason?.Team?.Name ?? "Visita",
            fixture.AwayTeamDivisionSeason?.DivisionSeasonId ?? Guid.Empty)).ToList();

        var standings = await _getStandingsUseCase.ExecuteAsync(
            new GetStandingsRequest { LeagueId = league.Id, SeasonId = season.Id, IsPublic = true },
            cancellationToken);

        var selected = divSeasons.OrderBy(ds => ds.Division.Name, StringComparer.OrdinalIgnoreCase).AsEnumerable();
        if (!string.IsNullOrWhiteSpace(divisionSlug) && !divisionSlug.Equals("all", StringComparison.OrdinalIgnoreCase))
        {
            var target = SlugHelper.NormalizeSlug(divisionSlug);
            selected = selected.Where(ds => SlugHelper.NormalizeSlug(ds.Division.Name) == target);
        }

        var page = new PredictionsPublicDto
        {
            SeasonName = season.Name,
            SeasonSlug = SlugHelper.NormalizeSlug(season.Name),
            GeneratedAtUtc = DateTime.UtcNow,
            Warning = sources.Any(PredictionComposer.PlayedOutsideTable)
                ? "Hay partidos marcados como jugados que la tabla oficial no suma. Las predicciones no los modifican ni los vuelven a calcular."
                : null
        };

        foreach (var division in selected)
        {
            var rows = standings.Divisions.FirstOrDefault(item => item.DivisionId == division.DivisionId)?.Standings
                ?? Array.Empty<TeamStandingDto>();
            var input = PredictionComposer.Build(division.DivisionId, division.Division.Name, division.Id, rows, sources);
            var fingerprint = PredictionFingerprint.Compute(input);
            var cacheKey = $"pred:{league.Id:N}:{season.Id:N}:{division.Id:N}:{fingerprint}";
            var stored = false;
            var cached = await _predictions.GetOrCreateAsync(
                cacheKey,
                () =>
                {
                    stored = true;
                    var outlook = PredictionComposer.BuildOutlook(input);
                    _logger.LogInformation(
                        "Predicciones {League} {Division} sims={Sims} ms={Ms} pending={Pending} published={Published}",
                        league.Slug,
                        division.Division.Name,
                        outlook.Simulations,
                        outlook.ElapsedMilliseconds,
                        outlook.PendingMatches,
                        outlook.Published);
                    return new CachedPrediction
                    {
                        Outlook = outlook,
                        GeneratedAtUtc = DateTime.UtcNow
                    };
                },
                TimeSpan.FromHours(6),
                cancellationToken);
            if (stored)
            {
                var snapshotDivision = SlugHelper.NormalizeSlug(division.Division.Name);
                await _snapshots.SaveAsync(
                    league.Slug,
                    page.SeasonSlug,
                    snapshotDivision,
                    cached.Outlook,
                    cancellationToken);
                await _forecasts.SaveAsync(
                    league.Slug,
                    page.SeasonSlug,
                    snapshotDivision,
                    cached.Outlook,
                    cancellationToken);
            }

            page.Divisions.Add(PredictionComposer.ToDto(
                cached.Outlook,
                division.Division.Name,
                SlugHelper.NormalizeSlug(division.Division.Name),
                cached.GeneratedAtUtc,
                teams));
            page.GeneratedAtUtc = cached.GeneratedAtUtc;
        }

        return page;
    }

    private static DateTime? KickoffOf(Fixture fixture)
    {
        if (fixture.MatchDate == null)
            return null;

        var text = fixture.MatchDate.Value.ToString("yyyy-MM-dd");
        if (fixture.StartTime != null)
            text += " " + fixture.StartTime.Value.ToString("HH:mm");

        return DateTime.TryParse(text, out var kickoff) ? kickoff : null;
    }

    public async Task<SeasonGroupedDto<MatchdayGroupDto>?> GetLeagueResultsAsync(string leagueSlug, string? seasonSlug, string? divisionSlug = null, int? round = null, CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueIfPublicAsync(leagueSlug, cancellationToken);
        if (league == null) return null;

        var season = await GetTargetSeasonAsync(league.Id, seasonSlug, cancellationToken);
        if (season == null) return null;

        var result = new SeasonGroupedDto<MatchdayGroupDto> { SeasonName = season.Name, SeasonSlug = SlugHelper.NormalizeSlug(season.Name) };

        var divSeasons = await _db.Set<DivisionSeason>().Include(ds => ds.Division)
            .Where(ds => ds.SeasonId == season.Id).ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(divisionSlug) && divisionSlug.ToLowerInvariant() != "all")
        {
            var targetDivSlug = SlugHelper.NormalizeSlug(divisionSlug);
            divSeasons = divSeasons.Where(ds => SlugHelper.NormalizeSlug(ds.Division.Name) == targetDivSlug).ToList();
        }

        var allFixturesQuery = _db.Set<Fixture>()
            .Include(f => f.HomeTeamDivisionSeason).ThenInclude(td => td.Team).ThenInclude(t => t.Club)
            .Include(f => f.AwayTeamDivisionSeason).ThenInclude(td => td.Team).ThenInclude(t => t.Club)
            .Include(f => f.Result)
            .Include(f => f.Field)
            .Where(f => f.SeasonId == season.Id &&
                        (f.Status == Domain.Enums.MatchStatus.COMPLETED ||
                         f.Status == Domain.Enums.MatchStatus.PLAYED ||
                         f.Status == Domain.Enums.MatchStatus.SUSPENDED));

        if (round.HasValue)
        {
            allFixturesQuery = allFixturesQuery.Where(f => f.RoundNumber == round.Value);
        }

        var allFixtures = await allFixturesQuery
            .OrderByDescending(f => f.MatchDate).ThenByDescending(f => f.StartTime)
            .ToListAsync(cancellationToken);

        foreach (var ds in divSeasons.OrderBy(x => x.Division.Name))
        {
            var matchesForDiv = allFixtures.Where(f => BelongsToDivisionSeason(f, ds.Id)).Select(f => MapToMatchDto(f, league.Slug, seasonSlug: SlugHelper.NormalizeSlug(season.Name))).ToList();
            if (matchesForDiv.Any())
            {
                var matchdays = matchesForDiv.GroupBy(m => allFixtures.First(f => f.Id == m.Id).RoundNumber)
                    .Select(g => new MatchdayGroupDto { Round = g.Key, Matches = g.ToList() })
                    .OrderByDescending(md => md.Round)
                    .ToList();

                result.Divisions.Add(new DivisionGroupDto<MatchdayGroupDto>
                {
                    DivisionName = ds.Division.Name,
                    DivisionSlug = SlugHelper.NormalizeSlug(ds.Division.Name),
                    Data = matchdays
                });
            }
        }
        return result;
    }

    public async Task<SeasonGroupedDto<MatchdayGroupDto>?> GetLeagueMatchesAsync(string leagueSlug, string? seasonSlug, string? divisionSlug = null, int? round = null, CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueIfPublicAsync(leagueSlug, cancellationToken);
        if (league == null) return null;

        var season = await GetTargetSeasonAsync(league.Id, seasonSlug, cancellationToken);
        if (season == null) return null;

        var result = new SeasonGroupedDto<MatchdayGroupDto> { SeasonName = season.Name, SeasonSlug = SlugHelper.NormalizeSlug(season.Name) };

        var divSeasons = await _db.Set<DivisionSeason>().Include(ds => ds.Division)
            .Where(ds => ds.SeasonId == season.Id).ToListAsync(cancellationToken);

        if (!string.IsNullOrWhiteSpace(divisionSlug) && divisionSlug.ToLowerInvariant() != "all")
        {
            var targetDivSlug = SlugHelper.NormalizeSlug(divisionSlug);
            divSeasons = divSeasons.Where(ds => SlugHelper.NormalizeSlug(ds.Division.Name) == targetDivSlug).ToList();
        }

        var seasonFixtures = await _db.Set<Fixture>()
            .Include(f => f.HomeTeamDivisionSeason).ThenInclude(td => td.Team).ThenInclude(t => t.Club)
            .Include(f => f.AwayTeamDivisionSeason).ThenInclude(td => td.Team).ThenInclude(t => t.Club)
            .Include(f => f.Result)
            .Include(f => f.Field)
            .Where(f => f.SeasonId == season.Id)
            .OrderBy(f => f.MatchDate).ThenBy(f => f.StartTime)
            .ToListAsync(cancellationToken);

        foreach (var ds in divSeasons.OrderBy(x => x.Division.Name))
        {
            var divFixtures = seasonFixtures.Where(f => BelongsToDivisionSeason(f, ds.Id)).ToList();
            var lastSettledRound = divFixtures
                .Where(f => CountsAsPublishedResult(f.Status))
                .Select(f => f.RoundNumber)
                .DefaultIfEmpty(0)
                .Max();

            var openFixtures = divFixtures
                .Where(f => !IsClosedForUpcoming(f.Status))
                .ToList();

            if (round.HasValue)
                openFixtures = openFixtures.Where(f => f.RoundNumber == round.Value).ToList();

            var matchesForDiv = openFixtures.Select(f => MapToMatchDto(f, league.Slug, seasonSlug: SlugHelper.NormalizeSlug(season.Name))).ToList();
            if (matchesForDiv.Count == 0 && !round.HasValue)
                continue;

            var matchdays = matchesForDiv
                .GroupBy(m => openFixtures.First(f => f.Id == m.Id).RoundNumber)
                .Select(g => new MatchdayGroupDto { Round = g.Key, Matches = g.ToList() })
                .OrderBy(md => md.Round)
                .ToList();

            var openRoundNumbers = matchdays.Select(md => md.Round).ToList();
            var defaultRound = ResolveDefaultOpenRound(openRoundNumbers, lastSettledRound);

            result.Divisions.Add(new DivisionGroupDto<MatchdayGroupDto>
            {
                DivisionName = ds.Division.Name,
                DivisionSlug = SlugHelper.NormalizeSlug(ds.Division.Name),
                DefaultRound = defaultRound,
                Data = matchdays
            });
        }
        return result;
    }

    public async Task<List<PublicAdvertisementDto>?> GetActiveAdvertisementsAsync(string leagueSlug, CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueIfPublicAsync(leagueSlug, cancellationToken);
        if (league == null) return null;

        var now = DateTime.UtcNow;
        var advertisements = await _db.Advertisements
            .AsNoTracking()
            .Where(a => a.LeagueId == league.Id && a.DeletedAt == null && a.IsActive)
            .Where(a => a.StartsAt == null || a.StartsAt <= now)
            .Where(a => a.EndsAt == null || a.EndsAt >= now)
            .Where(a => a.DesktopImageUrl != null || a.MobileImageUrl != null)
            .OrderByDescending(a => a.Priority)
            .ThenByDescending(a => a.CreatedAt)
            .ToListAsync(cancellationToken);

        return advertisements
            .Where(a => a.IsVisible(now))
            .Select(a => new PublicAdvertisementDto
            {
                Id = a.Id,
                AdvertiserName = a.AdvertiserName,
                Slot = a.Slot.ToString(),
                DesktopImageUrl = NormalizeAdImage(a.DesktopImageUrl),
                MobileImageUrl = NormalizeAdImage(a.MobileImageUrl),
                TargetUrl = SanitizeTargetUrl(a.TargetUrl),
            })
            .Where(a => a.DesktopImageUrl != null || a.MobileImageUrl != null)
            .ToList();
    }

    public async Task<LeagueDocumentsPublicDto?> GetLeagueDocumentsAsync(string leagueSlug, CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueIfPublicAsync(leagueSlug, cancellationToken);
        if (league == null) return null;

        var categories = await _db.LeagueDocumentCategories
            .AsNoTracking()
            .Where(c => c.LeagueId == league.Id && c.IsActive)
            .OrderBy(c => c.SortOrder)
            .ThenBy(c => c.Name)
            .ToListAsync(cancellationToken);

        var categoryIds = categories.Select(c => c.Id).ToList();
        var documents = await _db.LeagueDocuments
            .AsNoTracking()
            .Where(d => d.LeagueId == league.Id && d.IsPublished && categoryIds.Contains(d.CategoryId))
            .OrderBy(d => d.SortOrder)
            .ThenBy(d => d.Title)
            .ToListAsync(cancellationToken);

        var docsByCategory = documents.GroupBy(d => d.CategoryId).ToDictionary(g => g.Key, g => g.ToList());

        var result = new LeagueDocumentsPublicDto();
        foreach (var category in categories)
        {
            if (!docsByCategory.TryGetValue(category.Id, out var catsDocs) || catsDocs.Count == 0)
                continue;

            result.Categories.Add(new LeagueDocumentCategoryPublicDto
            {
                Id = category.Id,
                Name = category.Name,
                Slug = category.Slug,
                RequiresDocumentDate = category.RequiresDocumentDate,
                SortOrder = category.SortOrder,
                Documents = catsDocs.Select(d => new LeagueDocumentPublicDto
                {
                    Id = d.Id,
                    Title = d.Title,
                    Description = d.Description,
                    FileUrl = ResolvePublicUploadUrl(d.RelativePath, d.FileUrl),
                    ContentType = d.ContentType,
                    FileSizeBytes = d.FileSizeBytes,
                    OriginalFileName = d.OriginalFileName,
                    DocumentDate = d.DocumentDate,
                    IsImage = !string.IsNullOrWhiteSpace(d.ContentType) &&
                              d.ContentType.StartsWith("image/", StringComparison.OrdinalIgnoreCase),
                    SortOrder = d.SortOrder,
                }).ToList(),
            });
        }

        return result;
    }

    private static LeaguePublicDto MapLeague(League league)
    {
        return new LeaguePublicDto
        {
            Id = league.Id,
            Name = league.Name,
            Slug = league.Slug,
            Country = league.Country ?? string.Empty,
            Description = league.Description ?? string.Empty,
            LogoUrl = string.IsNullOrWhiteSpace(league.LogoUrl) ? null : league.LogoUrl,
            PrimaryColor = string.IsNullOrWhiteSpace(league.PrimaryColor) ? null : league.PrimaryColor,
            FontKey = string.IsNullOrWhiteSpace(league.FontKey) ? null : league.FontKey,
            HeroImageUrl = string.IsNullOrWhiteSpace(league.HeroImageUrl) ? null : league.HeroImageUrl,
            TeamHeroImageUrl = string.IsNullOrWhiteSpace(league.TeamHeroImageUrl) ? null : league.TeamHeroImageUrl,
            FacebookUrl = league.FacebookUrl,
            InstagramUrl = league.InstagramUrl,
            YouTubeUrl = league.YouTubeUrl,
            TikTokUrl = league.TikTokUrl,
            HasAnnualFinal = league.HasAnnualFinal
        };
    }

    private static string ResolvePublicUploadUrl(string? relativePath, string? fileUrl)
    {
        if (!string.IsNullOrWhiteSpace(relativePath))
        {
            var path = relativePath.Trim().Replace('\\', '/');
            if (!path.StartsWith('/'))
            {
                path = "/" + path;
            }

            if (path.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
            {
                return path;
            }
        }

        if (!string.IsNullOrWhiteSpace(fileUrl) &&
            Uri.TryCreate(fileUrl, UriKind.Absolute, out var uri))
        {
            var path = uri.AbsolutePath;
            if (path.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
            {
                return path;
            }
        }

        return fileUrl ?? string.Empty;
    }

    private static string? NormalizeAdImage(string? imageUrl)
    {
        if (string.IsNullOrWhiteSpace(imageUrl))
            return null;

        var resolved = ResolvePublicUploadUrl(imageUrl, imageUrl);
        return string.IsNullOrWhiteSpace(resolved) ? null : resolved;
    }

    private static string? SanitizeTargetUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url))
            return null;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri))
            return null;
        if (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)
            return null;
        return uri.ToString();
    }

    public async Task<LeagueChampionsPagePublicDto?> GetLeagueChampionsAsync(
        string leagueSlug,
        int? year,
        string? championship,
        string? division,
        Guid? teamId,
        string? view = null,
        CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueIfPublicAsync(leagueSlug, cancellationToken);
        if (league == null) return null;

        var all = await LoadVisibleLeagueChampionsAsync(league.Id, cancellationToken);
        var wantsAnnual = league.HasAnnualFinal && string.Equals(view?.Trim(), "anual", StringComparison.OrdinalIgnoreCase);

        var page = PublicChampionsComposer.ComposePage(
            league,
            all,
            year,
            wantsAnnual ? null : championship,
            wantsAnnual ? null : division,
            teamId,
            team => MapTeamDto(team, league.Slug));
        page.HasAnnualFinal = league.HasAnnualFinal;
        if (wantsAnnual)
            await FillAnnualFinalsAsync(page, league, all, year, cancellationToken);
        return page;
    }

    public async Task<LeagueChampionDetailPublicDto?> GetLeagueChampionDetailAsync(
        string leagueSlug,
        int year,
        string championshipSlug,
        string divisionSlug,
        CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueIfPublicAsync(leagueSlug, cancellationToken);
        if (league == null) return null;

        var all = await LoadVisibleLeagueChampionsAsync(league.Id, cancellationToken);
        var campaign = await TryBuildChampionCampaignAsync(league, all, year, championshipSlug, divisionSlug, cancellationToken);
        return PublicChampionsComposer.ComposeDetail(
            league,
            all,
            year,
            championshipSlug,
            divisionSlug,
            team => MapTeamDto(team, league.Slug),
            campaign);
    }

    public async Task<TeamHonoursPublicDto?> GetTeamHonoursAsync(
        string leagueSlug,
        string teamSlug,
        CancellationToken cancellationToken = default)
    {
        var league = await GetLeagueIfPublicAsync(leagueSlug, cancellationToken);
        if (league == null) return null;

        var team = await ResolveTeamAsync(league.Id, teamSlug, cancellationToken);
        if (team == null) return null;

        var all = await LoadVisibleLeagueChampionsAsync(league.Id, cancellationToken);
        return PublicChampionsComposer.ComposeHonours(
            league,
            all,
            team.Id,
            t => MapTeamDto(t, league.Slug));
    }

    private async Task FillAnnualFinalsAsync(
        LeagueChampionsPagePublicDto page,
        League league,
        IReadOnlyList<LeagueChampion> all,
        int? year,
        CancellationToken cancellationToken)
    {
        var sources = all.Select(title => new AnnualTitleSource(
            title.Year,
            title.ChampionshipName,
            title.DivisionName,
            title.DivisionId,
            new AnnualTitleSide(title.TeamId, title.Team?.CompetitionName ?? string.Empty, title.Team?.EffectiveLogoUrl))).ToList();
        var pairings = AnnualFinalBoard.Pair(sources);
        var selectedYear = year ?? page.Filters.SelectedYear ?? pairings.Select(p => p.Year).DefaultIfEmpty().Max();
        if (selectedYear == 0)
            selectedYear = page.Filters.Years.FirstOrDefault();

        var finals = await _db.LeagueAnnualFinals
            .AsNoTracking()
            .Include(f => f.Field)
            .Where(f => f.LeagueId == league.Id && f.DeletedAt == null)
            .ToListAsync(cancellationToken);
        var teams = await GetLeagueTeamsMapAsync(league.Id, cancellationToken);

        page.ShowAnnual = true;
        page.Groups = new List<LeagueChampionGroupPublicDto>();
        page.Filters.SelectedYear = selectedYear == 0 ? null : selectedYear;
        page.Filters.SelectedChampionship = AnnualFinalBoard.AnnualName;
        page.Filters.SelectedChampionshipSlug = "anual";
        page.Filters.SelectedDivision = null;
        page.Filters.SelectedDivisionSlug = null;
        page.AnnualFinals = pairings
            .Where(p => selectedYear == 0 || p.Year == selectedYear)
            .Select(p =>
            {
                var final = finals.FirstOrDefault(f =>
                    f.Year == p.Year
                    && f.DivisionKey == p.DivisionKey
                    && f.MatchesPairing(p.Apertura.TeamId, p.Clausura.TeamId));
                TeamPublicDto Map(Guid teamId) => teams.TryGetValue(teamId, out var team)
                    ? MapTeamDto(team, league.Slug)
                    : new TeamPublicDto { Id = teamId, Name = teamId == p.Apertura.TeamId ? p.Apertura.TeamName : p.Clausura.TeamName };

                TeamPublicDto? winner = null;
                if (p.SameChampion)
                    winner = Map(p.Apertura.TeamId);
                else if (final?.WinnerTeamId() is Guid winnerId)
                    winner = Map(winnerId);

                return new AnnualFinalPublicDto
                {
                    DivisionName = p.DivisionName,
                    DivisionSlug = PublicChampionsComposer.Normalize(p.DivisionName),
                    Apertura = Map(p.Apertura.TeamId),
                    Clausura = Map(p.Clausura.TeamId),
                    SameChampion = p.SameChampion,
                    MatchDate = final?.MatchDate,
                    StartTime = final?.StartTime?.ToString("HH:mm"),
                    FieldName = final?.Field?.Name,
                    Home = final == null ? null : Map(final.HomeTeamId),
                    Away = final == null ? null : Map(final.AwayTeamId),
                    HomeGoals = final?.HomeGoals,
                    AwayGoals = final?.AwayGoals,
                    HomePenalties = final?.HomePenalties,
                    AwayPenalties = final?.AwayPenalties,
                    Winner = winner,
                };
            })
            .ToList();
        page.TotalCount = page.AnnualFinals.Count;
    }

    private async Task<List<LeagueChampion>> LoadVisibleLeagueChampionsAsync(Guid leagueId, CancellationToken cancellationToken)
    {
        var titles = await LoadLeagueChampionsAsync(leagueId, cancellationToken);
        var finals = await _db.LeagueAnnualFinals
            .AsNoTracking()
            .Where(f => f.LeagueId == leagueId && f.DeletedAt == null)
            .ToListAsync(cancellationToken);
        return AnnualChampionSync.VisibleTitles(titles, finals);
    }

    private async Task<List<LeagueChampion>> LoadLeagueChampionsAsync(Guid leagueId, CancellationToken cancellationToken)
    {
        return await _db.LeagueChampions
            .AsNoTracking()
            .Include(c => c.Team)
                .ThenInclude(t => t.Club)
            .Include(c => c.Photos)
            .Where(c => c.LeagueId == leagueId && c.DeletedAt == null)
            .OrderByDescending(c => c.Year)
            .ThenByDescending(c => c.WonAt)
            .ThenBy(c => c.ChampionshipName)
            .ThenBy(c => c.DivisionName)
            .ToListAsync(cancellationToken);
    }

    private async Task<LeagueChampionCampaignPublicDto?> TryBuildChampionCampaignAsync(
        League league,
        IReadOnlyList<LeagueChampion> all,
        int year,
        string championshipSlug,
        string divisionSlug,
        CancellationToken cancellationToken)
    {
        var targetChamp = PublicChampionsComposer.Normalize(championshipSlug);
        var targetDiv = PublicChampionsComposer.Normalize(divisionSlug);
        var champion = all.FirstOrDefault(c =>
            c.Year == year
            && PublicChampionsComposer.Normalize(c.ChampionshipName) == targetChamp
            && PublicChampionsComposer.Normalize(c.DivisionName) == targetDiv);

        if (champion?.SeasonId == null || champion.DivisionId == null)
            return null;

        var season = await _db.Set<Season>()
            .AsNoTracking()
            .FirstOrDefaultAsync(s => s.Id == champion.SeasonId.Value && s.LeagueId == league.Id && s.IsPublic, cancellationToken);
        if (season == null)
            return null;

        var standings = await _getStandingsUseCase.ExecuteAsync(
            new GetStandingsRequest { LeagueId = league.Id, SeasonId = season.Id, IsPublic = true },
            cancellationToken);

        var row = standings.Divisions
            .FirstOrDefault(d => d.DivisionId == champion.DivisionId.Value)
            ?.Standings
            .FirstOrDefault(t => t.TeamId == champion.TeamId);

        if (row == null || row.Played <= 0)
            return null;

        return new LeagueChampionCampaignPublicDto
        {
            Played = row.Played,
            Points = row.Points,
            Wins = row.Wins,
            Draws = row.Draws,
            Losses = row.Losses,
            GoalsFor = row.GoalsFor
        };
    }

    private async Task<Dictionary<Guid, Dictionary<Guid, int>>> LoadPendingByDivisionAsync(Guid seasonId, CancellationToken cancellationToken)
    {
        var fixtures = await _db.Set<Fixture>()
            .AsNoTracking()
            .Where(f => f.SeasonId == seasonId)
            .Select(f => new
            {
                f.Status,
                HasResult = f.Result != null,
                HomeTeamId = f.HomeTeamDivisionSeason.TeamId,
                HomeDivisionSeasonId = f.HomeTeamDivisionSeason.DivisionSeasonId,
                AwayTeamId = f.AwayTeamDivisionSeason.TeamId,
                AwayDivisionSeasonId = f.AwayTeamDivisionSeason.DivisionSeasonId
            })
            .ToListAsync(cancellationToken);

        var pending = new Dictionary<Guid, Dictionary<Guid, int>>();
        foreach (var fixture in fixtures)
        {
            if (!TitleLock.IsPending(fixture.Status.ToString(), fixture.HasResult))
                continue;
            AddPending(pending, fixture.HomeDivisionSeasonId, fixture.HomeTeamId);
            AddPending(pending, fixture.AwayDivisionSeasonId, fixture.AwayTeamId);
        }

        return pending;
    }

    private static void AddPending(Dictionary<Guid, Dictionary<Guid, int>> pending, Guid divisionSeasonId, Guid teamId)
    {
        if (divisionSeasonId == Guid.Empty || teamId == Guid.Empty)
            return;

        if (!pending.TryGetValue(divisionSeasonId, out var teams))
        {
            teams = new Dictionary<Guid, int>();
            pending[divisionSeasonId] = teams;
        }

        teams[teamId] = teams.GetValueOrDefault(teamId) + 1;
    }

    private static List<StandingsRowPublicDto> MapStandings(
        IReadOnlyList<TeamStandingDto> rows,
        Dictionary<Guid, Team> teamsMap,
        IReadOnlyDictionary<Guid, int>? pendingByTeam)
    {
        pendingByTeam ??= new Dictionary<Guid, int>();
        var contenders = TitleLock.WithAbsentChallengers(
            rows.Select(row => new TitleLockTeam(
                row.TeamId,
                row.Position,
                row.Points,
                pendingByTeam.GetValueOrDefault(row.TeamId))).ToList(),
            pendingByTeam);
        var secured = TitleLock.SecuredIds(contenders);

        return rows.Select(row => new StandingsRowPublicDto
        {
            Position = row.Position,
            Played = row.Played,
            Won = row.Wins,
            Drawn = row.Draws,
            Lost = row.Losses,
            GoalsFor = row.GoalsFor,
            GoalsAgainst = row.GoalsAgainst,
            Points = row.Points,
            TitleSecured = secured.Contains(row.TeamId),
            Team = MapStandingTeam(row.TeamId, row.TeamName, teamsMap)
        }).ToList();
    }
}
