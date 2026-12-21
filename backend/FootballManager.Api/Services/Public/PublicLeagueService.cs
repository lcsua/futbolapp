using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FootballManager.Api.Models.Public;
using FootballManager.Application.Interfaces.Repositories;
using FootballManager.Application.UseCases.Leagues.GetLeague;
using FootballManager.Application.UseCases.Leagues.GetSeasonFixtures;
using FootballManager.Application.UseCases.Matches.GetMatches;
using FootballManager.Application.UseCases.Seasons.GetStandings;

namespace FootballManager.Api.Services.Public;

public class PublicLeagueService
{
    private readonly IGetLeagueUseCase _getLeagueUseCase;
    private readonly IGetStandingsUseCase _getStandingsUseCase;
    private readonly IGetMatchesUseCase _getMatchesUseCase;
    private readonly IGetSeasonFixturesUseCase _getSeasonFixturesUseCase;
    private readonly ILeagueRepository _leagueRepository;

    public PublicLeagueService(
        IGetLeagueUseCase getLeagueUseCase,
        IGetStandingsUseCase getStandingsUseCase,
        IGetMatchesUseCase getMatchesUseCase,
        IGetSeasonFixturesUseCase getSeasonFixturesUseCase,
        ILeagueRepository leagueRepository)
    {
        _getLeagueUseCase = getLeagueUseCase;
        _getStandingsUseCase = getStandingsUseCase;
        _getMatchesUseCase = getMatchesUseCase;
        _getSeasonFixturesUseCase = getSeasonFixturesUseCase;
        _leagueRepository = leagueRepository;
    }

    private async Task<Guid?> GetActiveSeasonIdAsync(Guid leagueId, CancellationToken cancellationToken)
    {
        var league = await _leagueRepository.GetByIdAsync(leagueId, cancellationToken);
        if (league == null) return null;
        var activeSeason = league.Seasons
            .Where(s => s.IsPublic)
            .OrderByDescending(s => s.IsActive)
            .ThenByDescending(s => s.StartDate)
            .FirstOrDefault();
        return activeSeason?.Id;
    }

    public async Task<LeaguePublicDto?> GetLeagueAsync(string slug, CancellationToken cancellationToken = default)
    {
        var league = await _leagueRepository.GetBySlugAsync(slug, cancellationToken);
        if (league == null || !league.IsPublic)
            return null;

        return new LeaguePublicDto
        {
            Id = league.Id,
            Name = league.Name,
            Slug = league.Slug,
            Country = league.Country,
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

    public async Task<List<StandingsRowPublicDto>> GetStandingsAsync(string slug, CancellationToken cancellationToken = default)
    {
        var league = await _leagueRepository.GetBySlugAsync(slug, cancellationToken);
        if (league == null || !league.IsPublic)
            return new List<StandingsRowPublicDto>();

        try
        {
            var leagueId = league.Id;
            var seasonId = await GetActiveSeasonIdAsync(leagueId, cancellationToken);
            if (!seasonId.HasValue) return new List<StandingsRowPublicDto>();

            var req = new GetStandingsRequest { LeagueId = leagueId, SeasonId = seasonId.Value, IsPublic = true, UserId = Guid.Empty };
            var res = await _getStandingsUseCase.ExecuteAsync(req, cancellationToken);

            var standingsList = new List<StandingsRowPublicDto>();
            if (res.Divisions == null || !res.Divisions.Any()) return standingsList;
            
            // For public API, we simplify by returning the first division or combining them if needed. (Normally leagues have one main division).
            var firstDiv = res.Divisions.First();
            foreach (var r in firstDiv.Standings)
            {
                standingsList.Add(new StandingsRowPublicDto
                {
                    Position = r.Position,
                    Played = r.Played,
                    Won = r.Wins,
                    Drawn = r.Draws,
                    Lost = r.Losses,
                    GoalsFor = r.GoalsFor,
                    GoalsAgainst = r.GoalsAgainst,
                    Points = r.Points,
                    Team = new TeamPublicDto { Id = r.TeamId, Name = r.TeamName, Slug = r.TeamId.ToString() }
                });
            }

            return standingsList;
        }
        catch { return new List<StandingsRowPublicDto>(); }
    }

    public async Task<List<MatchPublicDto>> GetResultsAsync(string slug, CancellationToken cancellationToken = default)
    {
        var league = await _leagueRepository.GetBySlugAsync(slug, cancellationToken);
        if (league == null || !league.IsPublic)
            return new List<MatchPublicDto>();

        try
        {
            var leagueId = league.Id;
            var seasonId = await GetActiveSeasonIdAsync(leagueId, cancellationToken);
            if (!seasonId.HasValue) return new List<MatchPublicDto>();

            var req = new GetMatchesRequest { LeagueId = leagueId, SeasonId = seasonId.Value, IsPublic = true, UserId = Guid.Empty };
            var res = await _getMatchesUseCase.ExecuteAsync(req, cancellationToken);

            var results = new List<MatchPublicDto>();
            foreach (var group in res.Rounds)
            {
                foreach (var match in group.Matches.Where(m => m.Status == "COMPLETED" || m.Status == "Finished"))
                {
                    results.Add(new MatchPublicDto
                    {
                        Id = match.Id,
                        Status = match.Status,
                        HomeScore = match.HomeScore,
                        AwayScore = match.AwayScore,
                        HomeTeam = new TeamPublicDto { Id = match.HomeTeamId, Name = match.HomeTeamName ?? "Local", Slug = match.HomeTeamId.ToString() },
                        AwayTeam = new TeamPublicDto { Id = match.AwayTeamId, Name = match.AwayTeamName ?? "Visitante", Slug = match.AwayTeamId.ToString() },
                        Kickoff = DateTime.TryParse(match.MatchDate + " " + match.KickoffTime, out var dt) ? dt : default,
                        FieldName = string.IsNullOrWhiteSpace(match.FieldName) ? null : match.FieldName.Trim()
                    });
                }
            }

            // Return latest 20 results
            return results.OrderByDescending(m => m.Kickoff).Take(20).ToList();
        }
        catch { return new List<MatchPublicDto>(); }
    }

    public async Task<List<MatchPublicDto>> GetFixtureAsync(string slug, CancellationToken cancellationToken = default)
    {
        var league = await _leagueRepository.GetBySlugAsync(slug, cancellationToken);
        if (league == null || !league.IsPublic)
            return new List<MatchPublicDto>();

        try
        {
            var leagueId = league.Id;
            var seasonId = await GetActiveSeasonIdAsync(leagueId, cancellationToken);
            if (!seasonId.HasValue) return new List<MatchPublicDto>();

            var req = new GetMatchesRequest { LeagueId = leagueId, SeasonId = seasonId.Value, IsPublic = true, UserId = Guid.Empty };
            var res = await _getMatchesUseCase.ExecuteAsync(req, cancellationToken);

            var fixtures = new List<MatchPublicDto>();
            foreach (var group in res.Rounds)
            {
                foreach (var match in group.Matches.Where(m => m.Status != "COMPLETED" && m.Status != "Finished"))
                {
                    fixtures.Add(new MatchPublicDto
                    {
                        Id = match.Id,
                        Status = match.Status,
                        HomeTeam = new TeamPublicDto { Id = match.HomeTeamId, Name = match.HomeTeamName ?? "Local", Slug = match.HomeTeamId.ToString() },
                        AwayTeam = new TeamPublicDto { Id = match.AwayTeamId, Name = match.AwayTeamName ?? "Visitante", Slug = match.AwayTeamId.ToString() },
                        Kickoff = DateTime.TryParse(match.MatchDate + " " + match.KickoffTime, out var dt) ? dt : default,
                        FieldName = string.IsNullOrWhiteSpace(match.FieldName) ? null : match.FieldName.Trim()
                    });
                }
            }

            return fixtures.OrderBy(m => m.Kickoff).Take(20).ToList();
        }
        catch { return new List<MatchPublicDto>(); }
    }
}
