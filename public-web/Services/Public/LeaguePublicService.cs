using PublicWeb.Helpers;
using PublicWeb.Models.Public;
using System.Net.Http.Json;
using Microsoft.Extensions.Caching.Memory;

namespace PublicWeb.Services.Public;

public class LeaguePublicService
{
    private readonly IHttpClientFactory _httpClientFactory;
    private readonly IMemoryCache _cache;
    private readonly ILogger<LeaguePublicService> _logger;

    public LeaguePublicService(IHttpClientFactory httpClientFactory, IMemoryCache cache, ILogger<LeaguePublicService> logger)
    {
        _httpClientFactory = httpClientFactory;
        _cache = cache;
        _logger = logger;
    }

    public async Task<List<LeagueViewModel>> GetPublicLeaguesAsync()
    {
        const string cacheKey = "ligas_publicas";
        if (_cache.TryGetValue(cacheKey, out List<LeagueViewModel>? leagues) && leagues != null)
            return leagues;

        try
        {
            var client = _httpClientFactory.CreateClient("BackendApi");
            var requestUri = new Uri(client.BaseAddress!, "liga");
            _logger.LogInformation("Fetching public leagues from {Url}", requestUri);

            leagues = await client.GetFromJsonAsync<List<LeagueViewModel>>(requestUri);
            if (leagues != null)
            {
                if (leagues.Count > 0)
                    _cache.Set(cacheKey, leagues, TimeSpan.FromMinutes(5));
                return leagues;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling backend API for public leagues list");
        }

        return new();
    }

    public async Task<LeagueViewModel?> GetLeagueBySlugAsync(string slug)
    {
        string cacheKey = $"liga_{slug}";
        if (_cache.TryGetValue(cacheKey, out LeagueViewModel? model)) return model;

        try
        {
            var client = _httpClientFactory.CreateClient("BackendApi");
            var requestUri = new Uri(client.BaseAddress!, $"liga/{slug}");
            _logger.LogInformation("Fetching league {Slug} from {Url}", slug, requestUri);

            model = await client.GetFromJsonAsync<LeagueViewModel>(requestUri);
            if (model != null)
            {
                _cache.Set(cacheKey, model, TimeSpan.FromMinutes(10));
                return model;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling backend API for league {Slug}", slug);
        }

        return null;
    }

    public async Task<List<SeasonViewModel>> GetLeagueMetaAsync(string slug)
    {
        string cacheKey = $"liga_meta_{slug}";
        if (_cache.TryGetValue(cacheKey, out List<SeasonViewModel>? meta)) return meta ?? new();

        try
        {
            var client = _httpClientFactory.CreateClient("BackendApi");
            meta = await client.GetFromJsonAsync<List<SeasonViewModel>>($"liga/{slug}/meta");
            if (meta != null)
            {
                _cache.Set(cacheKey, meta, TimeSpan.FromMinutes(15));
                return meta;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling backend API for meta in league {Slug}", slug);
        }

        return new();
    }

    public async Task<SeasonGroupedViewModel<StandingsRowViewModel>?> GetStandingsAsync(string leagueSlug, string? seasonSlug, string? divisionSlug)
    {
        string querySeason = string.IsNullOrWhiteSpace(seasonSlug) ? "" : $"season={seasonSlug}";
        string queryDiv = string.IsNullOrWhiteSpace(divisionSlug) || divisionSlug == "all" ? "" : $"division={divisionSlug}";
        string query = string.Join("&", new[] { querySeason, queryDiv }.Where(q => !string.IsNullOrEmpty(q)));
        query = string.IsNullOrEmpty(query) ? "" : "?" + query;

        string cacheKey = $"tabla_{leagueSlug}_{seasonSlug ?? "default"}_{divisionSlug ?? "all"}";
        if (_cache.TryGetValue(cacheKey, out SeasonGroupedViewModel<StandingsRowViewModel>? standings)) return standings;

        try
        {
            var client = _httpClientFactory.CreateClient("BackendApi");
            standings = await client.GetFromJsonAsync<SeasonGroupedViewModel<StandingsRowViewModel>>($"liga/{leagueSlug}/tabla{query}");
            if (standings != null)
            {
                _cache.Set(cacheKey, standings, TimeSpan.FromMinutes(5));
                return standings;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling backend API for standings in league {Slug}", leagueSlug);
        }

        return null;
    }

    public async Task<SimulatorPageViewModel?> GetSimulatorAsync(string leagueSlug, string? seasonSlug, string? divisionSlug)
    {
        string querySeason = string.IsNullOrWhiteSpace(seasonSlug) ? "" : $"season={Uri.EscapeDataString(seasonSlug)}";
        string queryDiv = string.IsNullOrWhiteSpace(divisionSlug) || divisionSlug == "all" ? "" : $"division={Uri.EscapeDataString(divisionSlug)}";
        string query = string.Join("&", new[] { querySeason, queryDiv }.Where(q => !string.IsNullOrEmpty(q)));
        query = string.IsNullOrEmpty(query) ? "" : "?" + query;

        string cacheKey = $"simulador_{leagueSlug}_{seasonSlug ?? "default"}_{divisionSlug ?? "all"}";
        if (_cache.TryGetValue(cacheKey, out SimulatorPageViewModel? cached)) return cached;

        try
        {
            var client = _httpClientFactory.CreateClient("BackendApi");
            var model = await client.GetFromJsonAsync<SimulatorPageViewModel>($"liga/{leagueSlug}/simulador{query}");
            if (model != null)
            {
                _cache.Set(cacheKey, model, TimeSpan.FromMinutes(1));
                return model;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling backend API for simulator in league {Slug}", leagueSlug);
        }

        return null;
    }

    public async Task<PredictionsPageViewModel?> GetPredictionsAsync(string leagueSlug, string? seasonSlug, string? divisionSlug)
    {
        string querySeason = string.IsNullOrWhiteSpace(seasonSlug) ? "" : $"season={Uri.EscapeDataString(seasonSlug)}";
        string queryDiv = string.IsNullOrWhiteSpace(divisionSlug) || divisionSlug == "all" ? "" : $"division={Uri.EscapeDataString(divisionSlug)}";
        string query = string.Join("&", new[] { querySeason, queryDiv }.Where(q => !string.IsNullOrEmpty(q)));
        query = string.IsNullOrEmpty(query) ? "" : "?" + query;

        string cacheKey = $"predicciones_{leagueSlug}_{seasonSlug ?? "default"}_{divisionSlug ?? "all"}";
        if (_cache.TryGetValue(cacheKey, out PredictionsPageViewModel? cached)) return cached;

        try
        {
            var client = _httpClientFactory.CreateClient("PredictionsApi");
            var model = await client.GetFromJsonAsync<PredictionsPageViewModel>($"liga/{leagueSlug}/predicciones{query}");
            if (model != null)
            {
                _cache.Set(cacheKey, model, TimeSpan.FromMinutes(5));
                return model;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling backend API for predictions in league {Slug}", leagueSlug);
        }

        return null;
    }

    public async Task<SeasonGroupedViewModel<MatchdayGroupViewModel>?> GetResultsAsync(string leagueSlug, string? seasonSlug, string? divisionSlug, int? round)
    {
        string querySeason = string.IsNullOrWhiteSpace(seasonSlug) ? "" : $"season={seasonSlug}";
        string queryDiv = string.IsNullOrWhiteSpace(divisionSlug) || divisionSlug == "all" ? "" : $"division={divisionSlug}";
        string queryRound = round.HasValue ? $"round={round}" : "";
        string query = string.Join("&", new[] { querySeason, queryDiv, queryRound }.Where(q => !string.IsNullOrEmpty(q)));
        query = string.IsNullOrEmpty(query) ? "" : "?" + query;

        string cacheKey = $"resultados_{leagueSlug}_{seasonSlug ?? "default"}_{divisionSlug ?? "all"}_{round?.ToString() ?? "all"}";
        if (_cache.TryGetValue(cacheKey, out SeasonGroupedViewModel<MatchdayGroupViewModel>? results)) return results;

        try
        {
            var client = _httpClientFactory.CreateClient("BackendApi");
            results = await client.GetFromJsonAsync<SeasonGroupedViewModel<MatchdayGroupViewModel>>($"liga/{leagueSlug}/resultados{query}");
            if (results != null)
            {
                MatchSlugHelper.ApplySeasonSlug(results);
                _cache.Set(cacheKey, results, TimeSpan.FromMinutes(5));
                return results;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling backend API for results in league {Slug}", leagueSlug);
        }

        return null;
    }

    public async Task<SeasonGroupedViewModel<MatchdayGroupViewModel>?> GetFixtureAsync(string leagueSlug, string? seasonSlug, string? divisionSlug, int? round)
    {
        string querySeason = string.IsNullOrWhiteSpace(seasonSlug) ? "" : $"season={seasonSlug}";
        string queryDiv = string.IsNullOrWhiteSpace(divisionSlug) || divisionSlug == "all" ? "" : $"division={divisionSlug}";
        string queryRound = round.HasValue ? $"round={round}" : "";
        string query = string.Join("&", new[] { querySeason, queryDiv, queryRound }.Where(q => !string.IsNullOrEmpty(q)));
        query = string.IsNullOrEmpty(query) ? "" : "?" + query;

        string cacheKey = $"fixture_{leagueSlug}_{seasonSlug ?? "default"}_{divisionSlug ?? "all"}_{round?.ToString() ?? "all"}";
        if (_cache.TryGetValue(cacheKey, out SeasonGroupedViewModel<MatchdayGroupViewModel>? fixture)) return fixture;

        try
        {
            var client = _httpClientFactory.CreateClient("BackendApi");
            fixture = await client.GetFromJsonAsync<SeasonGroupedViewModel<MatchdayGroupViewModel>>($"liga/{leagueSlug}/partidos{query}");
            if (fixture != null)
            {
                MatchSlugHelper.ApplySeasonSlug(fixture);
                _cache.Set(cacheKey, fixture, TimeSpan.FromMinutes(10));
                return fixture;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling backend API for fixture in league {Slug}", leagueSlug);
        }

        return null;
    }

    public async Task<LeagueDocumentsViewModel?> GetDocumentsAsync(string leagueSlug)
    {
        string cacheKey = $"liga_documentos_{leagueSlug}";
        if (_cache.TryGetValue(cacheKey, out LeagueDocumentsViewModel? cached) && cached != null)
            return cached;

        try
        {
            var client = _httpClientFactory.CreateClient("BackendApi");
            var model = await client.GetFromJsonAsync<LeagueDocumentsViewModel>($"liga/{leagueSlug}/documentos");
            if (model != null)
            {
                _cache.Set(cacheKey, model, TimeSpan.FromMinutes(5));
                return model;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling backend API for documents in league {Slug}", leagueSlug);
        }

        return null;
    }

    public async Task<List<PublicAdvertisementViewModel>> GetAdvertisementsAsync(string slug)
    {
        if (string.IsNullOrWhiteSpace(slug))
            return new();

        var cacheKey = $"liga_ads_{slug}";
        if (_cache.TryGetValue(cacheKey, out List<PublicAdvertisementViewModel>? cached) && cached != null)
            return cached;

        try
        {
            var client = _httpClientFactory.CreateClient("BackendApi");
            var ads = await client.GetFromJsonAsync<List<PublicAdvertisementViewModel>>($"liga/{Uri.EscapeDataString(slug)}/publicidad");
            if (ads != null)
            {
                _cache.Set(cacheKey, ads, TimeSpan.FromMinutes(2));
                return ads;
            }
        }
        catch (HttpRequestException ex) when (ex.StatusCode == System.Net.HttpStatusCode.NotFound)
        {
            _logger.LogDebug(ex, "Advertisements are not available for league {Slug}", slug);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling backend API for advertisements in league {Slug}", slug);
        }

        return new();
    }

    public async Task<ChampionsPageViewModel?> GetChampionsAsync(
        string leagueSlug,
        int? year = null,
        string? championship = null,
        string? division = null,
        Guid? teamId = null,
        string? vista = null)
    {
        var parts = new List<string>();
        if (year.HasValue) parts.Add($"year={year.Value}");
        var champ = string.IsNullOrWhiteSpace(championship) ? null : championship.Trim();
        var div = string.IsNullOrWhiteSpace(division) ? null : division.Trim();
        var annualView = string.Equals(vista?.Trim(), "anual", StringComparison.OrdinalIgnoreCase) ? "anual" : null;
        if (!string.IsNullOrWhiteSpace(champ)) parts.Add("championship=" + Uri.EscapeDataString(champ));
        if (!string.IsNullOrWhiteSpace(div)) parts.Add("division=" + Uri.EscapeDataString(div));
        if (teamId.HasValue) parts.Add("teamId=" + teamId.Value);
        if (annualView != null) parts.Add("vista=anual");
        var query = parts.Count == 0 ? string.Empty : "?" + string.Join("&", parts);
        var cacheKey = $"campeones_{leagueSlug}_{year?.ToString() ?? "default"}_{(champ?.ToLowerInvariant() ?? "all")}_{(div?.ToLowerInvariant() ?? "all")}_{teamId?.ToString() ?? "any"}_{annualView ?? "salon"}";
        if (_cache.TryGetValue(cacheKey, out ChampionsPageViewModel? cached) && cached != null)
            return cached;

        try
        {
            var client = _httpClientFactory.CreateClient("ChampionsApi");
            var model = await client.GetFromJsonAsync<ChampionsPageViewModel>($"liga/{leagueSlug}/campeones{query}");
            if (model != null)
            {
                _cache.Set(cacheKey, model, TimeSpan.FromMinutes(5));
                return model;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling backend API for champions in league {Slug}", leagueSlug);
        }

        return null;
    }

    public async Task<ChampionDetailViewModel?> GetChampionDetailAsync(
        string leagueSlug,
        int year,
        string championshipSlug,
        string divisionSlug)
    {
        var cacheKey = $"campeon_{leagueSlug}_{year}_{championshipSlug}_{divisionSlug}";
        if (_cache.TryGetValue(cacheKey, out ChampionDetailViewModel? cached) && cached != null)
            return cached;

        try
        {
            var client = _httpClientFactory.CreateClient("ChampionsApi");
            var path = $"liga/{leagueSlug}/campeones/{year}/{Uri.EscapeDataString(championshipSlug)}/{Uri.EscapeDataString(divisionSlug)}";
            var model = await client.GetFromJsonAsync<ChampionDetailViewModel>(path);
            if (model != null)
            {
                _cache.Set(cacheKey, model, TimeSpan.FromMinutes(5));
                return model;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling backend API for champion detail in league {Slug}", leagueSlug);
        }

        return null;
    }

    public async Task<TeamHonoursViewModel?> GetTeamHonoursAsync(string leagueSlug, string teamSlug)
    {
        var cacheKey = $"palmares_{leagueSlug}_{teamSlug}";
        if (_cache.TryGetValue(cacheKey, out TeamHonoursViewModel? cached) && cached != null)
            return cached;

        try
        {
            var client = _httpClientFactory.CreateClient("ChampionsApi");
            var model = await client.GetFromJsonAsync<TeamHonoursViewModel>(
                $"liga/{leagueSlug}/equipo/{Uri.EscapeDataString(teamSlug)}/palmares");
            if (model != null)
            {
                _cache.Set(cacheKey, model, TimeSpan.FromMinutes(5));
                return model;
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Error calling backend API for team honours in league {Slug}", leagueSlug);
        }

        return null;
    }
}
