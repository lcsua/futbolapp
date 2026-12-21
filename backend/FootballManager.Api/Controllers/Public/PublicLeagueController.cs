using FootballManager.Api.Services.Public;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace FootballManager.Api.Controllers.Public;

[ApiController]
[Route("api/public/liga/{leagueSlug}")]
[AllowAnonymous]
public class PublicLeagueController : ControllerBase
{
    private readonly PublicStructuredService _service;

    public PublicLeagueController(PublicStructuredService service)
    {
        _service = service;
    }

    [HttpGet]
    public async Task<IActionResult> GetLeague(string leagueSlug)
    {
        var result = await _service.GetLeagueSummaryAsync(leagueSlug);
        if (result == null) return NotFound();
        return Ok(result);
    }

    [HttpGet("torneo/{seasonSlug}/equipo/{teamSlug}")]
    public async Task<IActionResult> GetTeamSummary(
        string leagueSlug,
        string seasonSlug,
        string teamSlug,
        [FromQuery] int nextPage = 1,
        [FromQuery] int resultsPage = 1,
        [FromQuery] int pageSize = 5)
    {
        var result = await _service.GetTeamSummaryAsync(leagueSlug, teamSlug, seasonSlug, nextPage, resultsPage, pageSize);
        if (result == null) return NotFound();
        return Ok(result);
    }

    [HttpGet("equipo/{teamSlug}")]
    public async Task<IActionResult> GetTeamSummaryByLeague(
        string leagueSlug,
        string teamSlug,
        [FromQuery] string? season,
        [FromQuery] int nextPage = 1,
        [FromQuery] int resultsPage = 1,
        [FromQuery] int pageSize = 5)
    {
        var result = await _service.GetTeamSummaryAsync(leagueSlug, teamSlug, season, nextPage, resultsPage, pageSize);
        if (result == null) return NotFound();
        return Ok(result);
    }

    [HttpGet("meta")]
    public async Task<IActionResult> GetLeagueMeta(string leagueSlug)
    {
        var result = await _service.GetLeagueMetaAsync(leagueSlug);
        return Ok(result);
    }

    [HttpGet("predicciones")]
    public async Task<IActionResult> GetPredictions(string leagueSlug, [FromQuery] string? season, [FromQuery] string? division)
    {
        var result = await _service.GetPredictionsAsync(leagueSlug, season, division);
        if (result == null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=300";
        return Ok(result);
    }

    [HttpGet("simulador")]
    public async Task<IActionResult> GetSimulator(string leagueSlug, [FromQuery] string? season, [FromQuery] string? division)
    {
        var result = await _service.GetSimulatorAsync(leagueSlug, season, division);
        if (result == null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=60";
        return Ok(result);
    }

    [HttpGet("tabla")]
    public async Task<IActionResult> GetStandings(string leagueSlug, [FromQuery] string? season, [FromQuery] string? division)
    {
        var result = await _service.GetLeagueStandingsAsync(leagueSlug, season, division);
        if (result == null) return NotFound();
        return Ok(result);
    }

    [HttpGet("resultados")]
    public async Task<IActionResult> GetResults(string leagueSlug, [FromQuery] string? season, [FromQuery] string? division, [FromQuery] int? round)
    {
        var result = await _service.GetLeagueResultsAsync(leagueSlug, season, division, round);
        if (result == null) return NotFound();
        return Ok(result);
    }

    [HttpGet("partidos")]
    public async Task<IActionResult> GetMatches(string leagueSlug, [FromQuery] string? season, [FromQuery] string? division, [FromQuery] int? round)
    {
        var result = await _service.GetLeagueMatchesAsync(leagueSlug, season, division, round);
        if (result == null) return NotFound();
        return Ok(result);
    }

    [HttpGet("publicidad")]
    public async Task<IActionResult> GetAdvertisements(string leagueSlug)
    {
        var result = await _service.GetActiveAdvertisementsAsync(leagueSlug);
        if (result == null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=120";
        return Ok(result);
    }

    [HttpGet("documentos")]
    public async Task<IActionResult> GetDocuments(string leagueSlug)
    {
        var result = await _service.GetLeagueDocumentsAsync(leagueSlug);
        if (result == null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=300";
        return Ok(result);
    }

    [HttpGet("campeones")]
    public async Task<IActionResult> GetChampions(
        string leagueSlug,
        [FromQuery] int? year,
        [FromQuery] string? championship,
        [FromQuery] string? division,
        [FromQuery] Guid? teamId,
        [FromQuery] string? vista)
    {
        var result = await _service.GetLeagueChampionsAsync(leagueSlug, year, championship, division, teamId, vista);
        if (result == null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=300";
        return Ok(result);
    }

    [HttpGet("campeones/{year:int}/{championshipSlug}/{divisionSlug}")]
    public async Task<IActionResult> GetChampionDetail(
        string leagueSlug,
        int year,
        string championshipSlug,
        string divisionSlug)
    {
        var result = await _service.GetLeagueChampionDetailAsync(leagueSlug, year, championshipSlug, divisionSlug);
        if (result == null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=300";
        return Ok(result);
    }

    [HttpGet("equipo/{teamSlug}/palmares")]
    public async Task<IActionResult> GetTeamHonours(string leagueSlug, string teamSlug)
    {
        var result = await _service.GetTeamHonoursAsync(leagueSlug, teamSlug);
        if (result == null) return NotFound();
        Response.Headers.CacheControl = "public, max-age=300";
        return Ok(result);
    }
}
