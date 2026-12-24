using Microsoft.AspNetCore.Mvc;
using PublicWeb.Helpers;
using PublicWeb.Models.Public;
using PublicWeb.Services.Public;

namespace PublicWeb.Controllers.Public.V2;

/// <summary>
/// Public league UI (ex-V2). Serves canonical /ligas/{slug}/… routes.
/// </summary>
[Route("ligas")]
public class V2LeagueController : Controller
{
    // The Resumen chart uses the newest finished matches. Page 1 already
    // asks for PartidosPageSize; this covers the separate summary call.
    private const int SummaryPageSize = 10;
    private const int PartidosPageSize = 10;

    private readonly LeaguePublicService _leagueService;
    private readonly TeamPublicService _teamService;
    private readonly MatchPreviewService _previewService;

    public V2LeagueController(
        LeaguePublicService leagueService,
        TeamPublicService teamService,
        MatchPreviewService previewService)
    {
        _leagueService = leagueService;
        _teamService = teamService;
        _previewService = previewService;
    }

    /// <summary>League home / Resumen — must be registered before Team ({slug}/{teamSlug}).</summary>
    [HttpGet("{slug}")]
    public async Task<IActionResult> Home(string slug, [FromQuery] string? season, [FromQuery] string? division)
    {
        var league = await _leagueService.GetLeagueBySlugAsync(slug);
        if (league == null) return NotFound();

        var meta = await _leagueService.GetLeagueMetaAsync(slug);
        var selectedSeason = meta.FirstOrDefault(s =>
                                !string.IsNullOrWhiteSpace(season)
                                && string.Equals(s.Slug, season, StringComparison.OrdinalIgnoreCase))
            ?? meta.FirstOrDefault(s => s.IsActive)
            ?? meta.FirstOrDefault();
        var seasonSlug = selectedSeason?.Slug;

        var calendarTask = LoadFixtureCalendarAsync(slug, seasonSlug, null);
        var standingsTask = _leagueService.GetStandingsAsync(slug, seasonSlug, null);
        var navTask = BuildLeagueNavAsync(slug, meta, seasonSlug, division);
        var championYear = selectedSeason == null ? null : LeagueSectionNavigator.ResolveSeasonYear(selectedSeason);
        var annualTask = league.HasAnnualFinal
            ? _leagueService.GetChampionsAsync(slug, championYear, vista: "anual")
            : Task.FromResult<ChampionsPageViewModel?>(null);
        var championsTask = _leagueService.GetChampionsAsync(slug, championYear);
        await Task.WhenAll(calendarTask, standingsTask, navTask, annualTask, championsTask);

        var calendar = await calendarTask;
        var standings = await standingsTask;
        var nav = await navTask;
        var annual = await annualTask;
        var champions = await championsTask;
        ViewBag.LeagueNav = nav;

        // Landing follows championship phase, but Resumen stays reachable via ?section=resumen.
        var stayOnResumen = string.Equals(Request.Query["section"], "resumen", StringComparison.OrdinalIgnoreCase);
        if (!stayOnResumen
            && !string.Equals(nav.DefaultSectionKey, LeagueSectionNavigator.Resumen, StringComparison.Ordinal))
        {
            // Sections that require a division hit MissingDivisionGate (NoIndex) without one.
            // Pick the first season division so humans land on real content, like crawlers do.
            // If there is no season/division to land on, stay on Resumen (indexable).
            var redirectDivision = string.IsNullOrWhiteSpace(division) || division == "all" ? null : division;
            var needsDivision = nav.DefaultSectionKey is LeagueSectionNavigator.Posiciones
                or LeagueSectionNavigator.Fixture
                or LeagueSectionNavigator.Resultados
                or LeagueSectionNavigator.Predicciones;
            var canLandOnDivision = selectedSeason?.Divisions.Count > 0;
            if (!needsDivision || canLandOnDivision)
            {
                if (redirectDivision == null && needsDivision && canLandOnDivision)
                    redirectDivision = selectedSeason!.Divisions[0].Slug;

                var target = redirectDivision == null || string.Equals(redirectDivision, division, StringComparison.OrdinalIgnoreCase)
                    ? nav.Sections.FirstOrDefault(section => section.Key == nav.DefaultSectionKey)?.Href
                    : null;
                target ??= LeagueSectionNavigator.BuildHref(slug, nav.DefaultSectionKey, seasonSlug, redirectDivision,
                    (nav.PreferredChampionYear, nav.PreferredChampionshipSlug, nav.PreferredChampionshipName));
                return LocalRedirect(Url.Content(target)!);
            }
        }

        var model = LeagueHomeComposer.Compose(
            league,
            calendar?.SeasonName ?? standings?.SeasonName ?? selectedSeason?.Name ?? string.Empty,
            calendar?.SeasonSlug ?? standings?.SeasonSlug ?? selectedSeason?.Slug ?? string.Empty,
            selectedSeason?.Divisions ?? new List<DivisionViewModel>(),
            standings,
            calendar,
            division,
            annual?.AnnualFinals,
            selectedSeason,
            champions);

        ViewBag.League = league;
        ViewBag.Seasons = meta;
        ViewBag.V2ActiveNav = "ligas";
        ViewBag.V2LeagueTab = "resumen";
        ViewBag.SeasonName = model.SeasonName;
        ViewBag.SeasonSlug = model.SeasonSlug;
        ViewBag.LeagueSlug = league.Slug;
        ViewBag.PageLabel = "Resumen";
        ViewBag.LeagueHeroStats = model.Stats;

        return View("~/Views/V2/LeagueHome.cshtml", model);
    }

    /// <summary>League information — documents / about (V1 data, V2 presentation).</summary>
    [HttpGet("{slug}/informacion")]
    public async Task<IActionResult> Information(string slug, [FromQuery] string? season)
    {
        var league = await _leagueService.GetLeagueBySlugAsync(slug);
        if (league == null) return NotFound();

        var meta = await _leagueService.GetLeagueMetaAsync(slug);
        var docs = await _leagueService.GetDocumentsAsync(slug) ?? new LeagueDocumentsViewModel();
        var selectedSeason = meta.FirstOrDefault(s =>
                                !string.IsNullOrWhiteSpace(season)
                                && string.Equals(s.Slug, season, StringComparison.OrdinalIgnoreCase))
            ?? meta.FirstOrDefault(s => s.IsActive)
            ?? meta.FirstOrDefault();

        ViewBag.League = league;
        ViewBag.Seasons = meta;
        ViewBag.LeagueDocuments = docs;
        ViewBag.V2ActiveNav = "ligas";
        ViewBag.V2LeagueTab = "informacion";
        ViewBag.SeasonName = selectedSeason?.Name;
        ViewBag.SeasonSlug = selectedSeason?.Slug;
        ViewBag.LeagueSlug = league.Slug;
        ViewBag.PageLabel = "Información";
        await ApplySeasonHeroStatsAsync(slug, meta, season);

        return View("~/Views/V2/Information.cshtml", league);
    }

    /// <summary>Hall of fame — registered titles only. Must be before Team ({slug}/{teamSlug}).</summary>
    [HttpGet("{slug}/campeones")]
    public async Task<IActionResult> Champions(
        string slug,
        [FromQuery] int? year,
        [FromQuery] string? championship,
        [FromQuery] string? division,
        [FromQuery] string? season,
        [FromQuery] string? vista)
    {
        var league = await _leagueService.GetLeagueBySlugAsync(slug);
        if (league == null) return NotFound();

        var meta = await _leagueService.GetLeagueMetaAsync(slug);
        // Champions "division" is a title label slug, not a league division filter for tabs/hero.
        var nav = await BuildLeagueNavAsync(slug, meta, season, null);
        ViewBag.LeagueNav = nav;

        // Landing on Campeones for a just-finished season should open that edition, not older history.
        if (!year.HasValue && string.IsNullOrWhiteSpace(championship)
            && !string.Equals(vista, "anual", StringComparison.OrdinalIgnoreCase)
            && nav.Phase == LeagueSeasonPhase.FinishedWithChampions
            && nav.PreferredChampionYear.HasValue)
        {
            year = nav.PreferredChampionYear;
            championship = nav.PreferredChampionshipSlug;
        }

        var pageTask = _leagueService.GetChampionsAsync(slug, year, championship, division, vista: vista);
        var heroTask = ApplySeasonHeroStatsAsync(slug, meta, season);
        await Task.WhenAll(pageTask, heroTask);
        var model = await pageTask ?? new ChampionsPageViewModel
        {
            LeagueName = league.Name,
            LeagueSlug = league.Slug
        };

        ViewBag.League = league;
        ViewBag.Seasons = meta;
        ViewBag.V2ActiveNav = "ligas";
        ViewBag.V2LeagueTab = "campeones";
        ViewBag.LeagueSlug = league.Slug;
        ViewBag.PageLabel = "Campeones";

        return View("~/Views/V2/Champions.cshtml", model);
    }

    /// <summary>Single title detail — must be registered before Team ({slug}/{teamSlug}).</summary>
    [HttpGet("{slug}/campeones/{year:int}/{championshipSlug}/{divisionSlug}")]
    public async Task<IActionResult> ChampionDetail(
        string slug,
        int year,
        string championshipSlug,
        string divisionSlug)
    {
        var league = await _leagueService.GetLeagueBySlugAsync(slug);
        if (league == null) return NotFound();

        var meta = await _leagueService.GetLeagueMetaAsync(slug);
        ViewBag.LeagueNav = await BuildLeagueNavAsync(slug, meta, null, null);
        var detailTask = _leagueService.GetChampionDetailAsync(slug, year, championshipSlug, divisionSlug);
        var heroTask = ApplySeasonHeroStatsAsync(slug, meta, null);
        await Task.WhenAll(detailTask, heroTask);
        var model = await detailTask;
        if (model == null) return NotFound();

        ViewBag.League = league;
        ViewBag.Seasons = meta;
        ViewBag.V2ActiveNav = "ligas";
        ViewBag.V2LeagueTab = "campeones";
        ViewBag.LeagueSlug = league.Slug;
        ViewBag.PageLabel = "Campeón";

        return View("~/Views/V2/ChampionDetail.cshtml", model);
    }

    /// <summary>League results — must be registered before Team ({slug}/{teamSlug}).</summary>
    [HttpGet("{slug}/resultados")]
    public async Task<IActionResult> Results(
        string slug,
        [FromQuery] string? season,
        [FromQuery] string? division,
        [FromQuery] int? round)
    {
        var league = await _leagueService.GetLeagueBySlugAsync(slug);
        if (league == null) return NotFound();

        var meta = await _leagueService.GetLeagueMetaAsync(slug);
        var gate = MissingDivisionGate(slug, league, meta, season, division, "resultados", "resultados", "Resultados");
        if (gate != null) return gate;
        // Same as V1: load all rounds for pills; round filter applied in the view.
        var resultsTask = _leagueService.GetResultsAsync(slug, season, division, null);
        var heroTask = ApplySeasonHeroStatsAsync(slug, meta, season);
        await Task.WhenAll(resultsTask, heroTask);
        var results = await resultsTask;

        ViewBag.League = league;
        ViewBag.Seasons = meta;
        ViewBag.Division = string.IsNullOrWhiteSpace(division) ? "all" : division;
        ViewBag.Round = round;
        ViewBag.V2ActiveNav = "ligas";
        ViewBag.V2LeagueTab = "resultados";
        ViewBag.LeagueSlug = league.Slug;

        return View("~/Views/V2/Results.cshtml", results);
    }

    /// <summary>League standings — must be registered before Team ({slug}/{teamSlug}).</summary>
    [HttpGet("{slug}/posiciones")]
    public async Task<IActionResult> Standings(
        string slug,
        [FromQuery] string? season,
        [FromQuery] string? division)
    {
        var league = await _leagueService.GetLeagueBySlugAsync(slug);
        if (league == null) return NotFound();

        var meta = await _leagueService.GetLeagueMetaAsync(slug);
        var gate = MissingDivisionGate(slug, league, meta, season, division, "posiciones", "posiciones", "Posiciones");
        if (gate != null) return gate;
        var standingsTask = _leagueService.GetStandingsAsync(slug, season, division);
        var heroTask = ApplySeasonHeroStatsAsync(slug, meta, season);
        await Task.WhenAll(standingsTask, heroTask);
        var standings = await standingsTask;

        ViewBag.League = league;
        ViewBag.Seasons = meta;
        ViewBag.Division = string.IsNullOrWhiteSpace(division) ? "all" : division;
        ViewBag.V2ActiveNav = "ligas";
        ViewBag.V2LeagueTab = "posiciones";
        ViewBag.LeagueSlug = league.Slug;

        return View("~/Views/V2/Standings.cshtml", standings);
    }

    /// <summary>Automatic championship predictions. The manual simulator stays available at its own URL.</summary>
    [HttpGet("{slug}/predicciones")]
    public async Task<IActionResult> Predictions(
        string slug,
        [FromQuery] string? season,
        [FromQuery] string? division,
        [FromQuery] string? equipo)
    {
        var league = await _leagueService.GetLeagueBySlugAsync(slug);
        if (league == null) return NotFound();

        var meta = await _leagueService.GetLeagueMetaAsync(slug);
        var gate = MissingDivisionGate(slug, league, meta, season, division, "predicciones", "predicciones", "Predicciones");
        if (gate != null) return gate;
        var selectedDivision = division!;
        var predictionsTask = _leagueService.GetPredictionsAsync(slug, season, selectedDivision);
        var heroTask = ApplySeasonHeroStatsAsync(slug, meta, season);
        await Task.WhenAll(predictionsTask, heroTask);
        var model = await predictionsTask ?? new PredictionsPageViewModel
        {
            Warning = "No se pudieron cargar las predicciones. La tabla oficial no fue modificada."
        };

        ViewBag.League = league;
        ViewBag.Seasons = meta;
        ViewBag.Division = selectedDivision;
        ViewBag.FocusTeam = equipo;
        ViewBag.V2ActiveNav = "ligas";
        ViewBag.V2LeagueTab = "predicciones";
        ViewBag.LeagueSlug = league.Slug;
        ViewBag.SeasonName ??= model.SeasonName;
        ViewBag.SeasonSlug ??= model.SeasonSlug;

        return View("~/Views/V2/Predictions.cshtml", model);
    }

    /// <summary>Manual championship simulator, kept for a future prode and hidden from public navigation.</summary>
    [HttpGet("{slug}/simulador")]
    public async Task<IActionResult> Simulator(
        string slug,
        [FromQuery] string? season,
        [FromQuery] string? division,
        [FromQuery] string? equipo)
    {
        var league = await _leagueService.GetLeagueBySlugAsync(slug);
        if (league == null) return NotFound();

        var meta = await _leagueService.GetLeagueMetaAsync(slug);
        var selectedDivision = string.IsNullOrWhiteSpace(division) ? "all" : division;
        var simulatorTask = _leagueService.GetSimulatorAsync(slug, season, selectedDivision);
        var heroTask = ApplySeasonHeroStatsAsync(slug, meta, season);
        await Task.WhenAll(simulatorTask, heroTask);
        var model = await simulatorTask ?? new SimulatorPageViewModel
        {
            Supported = false,
            Limitation = "No se pudo cargar el simulador. La tabla oficial no fue modificada."
        };

        ViewBag.League = league;
        ViewBag.Seasons = meta;
        ViewBag.Division = selectedDivision;
        ViewBag.FocusTeam = equipo;
        ViewBag.V2ActiveNav = "ligas";
        ViewBag.V2LeagueTab = "simulador";
        ViewBag.LeagueSlug = league.Slug;
        ViewBag.SeasonName ??= model.SeasonName;
        ViewBag.SeasonSlug ??= model.SeasonSlug;

        return View("~/Views/V2/Simulator.cshtml", model);
    }

    /// <summary>League fixture — must be registered before Team ({slug}/{teamSlug}).</summary>
    [HttpGet("{slug}/fixture")]
    public async Task<IActionResult> Fixture(
        string slug,
        [FromQuery] string? season,
        [FromQuery] string? division,
        [FromQuery] int? fecha,
        [FromQuery] int? round)
    {
        var league = await _leagueService.GetLeagueBySlugAsync(slug);
        if (league == null) return NotFound();

        var meta = await _leagueService.GetLeagueMetaAsync(slug);
        var gate = MissingDivisionGate(slug, league, meta, season, division, "fixture", "fixture", "Fixture");
        if (gate != null) return gate;
        var calendarTask = LoadFixtureCalendarAsync(slug, season, division);
        var heroTask = ApplySeasonHeroStatsAsync(slug, meta, season);
        await Task.WhenAll(calendarTask, heroTask);
        var calendar = await calendarTask;

        ViewBag.League = league;
        ViewBag.Seasons = meta;
        ViewBag.Division = string.IsNullOrWhiteSpace(division) ? "all" : division;
        ViewBag.Fecha = fecha ?? round;
        ViewBag.V2ActiveNav = "ligas";
        ViewBag.V2LeagueTab = "fixture";
        ViewBag.SeasonName ??= calendar?.SeasonName;
        ViewBag.SeasonSlug ??= calendar?.SeasonSlug;
        ViewBag.LeagueSlug = league.Slug;

        return View("~/Views/V2/Fixture.cshtml", calendar);
    }

    /// <summary>
    /// HTML fragment for in-page fecha navigation.
    /// With a concrete division: one independent block. With all: full board.
    /// </summary>
    [HttpGet("{slug}/fixture/fragment")]
    public async Task<IActionResult> FixtureFragment(
        string slug,
        [FromQuery] string? season,
        [FromQuery] string? division,
        [FromQuery] int? fecha,
        [FromQuery] int? round)
    {
        var league = await _leagueService.GetLeagueBySlugAsync(slug);
        if (league == null) return NotFound();

        var calendar = await LoadFixtureCalendarAsync(slug, season, division);
        if (calendar == null) return NotFound();

        var selectedDivision = string.IsNullOrWhiteSpace(division) ? "all" : division;
        var selectedFecha = fecha ?? round;

        ViewBag.League = league;
        ViewBag.Division = selectedDivision;
        ViewBag.Fecha = selectedFecha;
        ViewBag.LeagueSlug = league.Slug;
        ViewBag.SeasonSlug = calendar.SeasonSlug;
        ViewBag.SeasonName = calendar.SeasonName;

        // Per-division AJAX navigation: return only that block.
        if (!string.Equals(selectedDivision, "all", StringComparison.OrdinalIgnoreCase)
            && calendar.Divisions.Count == 1)
        {
            ViewData["LeagueSlug"] = league.Slug;
            ViewData["SeasonSlug"] = calendar.SeasonSlug;
            ViewData["PageDivision"] = selectedDivision;
            ViewData["BlockFecha"] = selectedFecha;
            return PartialView("~/Views/V2/Fixture/_FixtureDivisionBlock.cshtml", calendar.Divisions[0]);
        }

        return PartialView("~/Views/V2/Fixture/_FixtureBoard.cshtml", calendar);
    }

    private async Task<SeasonGroupedViewModel<MatchdayGroupViewModel>?> LoadFixtureCalendarAsync(
        string slug,
        string? season,
        string? division)
    {
        var resultsTask = _leagueService.GetResultsAsync(slug, season, division, null);
        var upcomingTask = _leagueService.GetFixtureAsync(slug, season, division, null);
        await Task.WhenAll(resultsTask, upcomingTask);

        var results = await resultsTask;
        var upcoming = await upcomingTask;
        if (results == null && upcoming == null) return null;

        return FixtureCalendarHelper.MergeCalendar(results, upcoming);
    }

    [HttpGet("{slug}/{teamSlug}")]
    public async Task<IActionResult> Team(
        string slug,
        string teamSlug,
        [FromQuery] string? season,
        [FromQuery] string? tab,
        [FromQuery] int? resultadosPage,
        [FromQuery] int? proximosPage,
        [FromQuery] int? resultsPage,
        [FromQuery] int? nextPage)
    {
        if (IsReservedTeamSlug(teamSlug))
            return NotFound();

        var activeTab = NormalizeTab(tab);
        var rPage = Math.Max(1, resultadosPage ?? resultsPage ?? 1);
        var nPage = Math.Max(1, proximosPage ?? nextPage ?? 1);

        TeamDetailViewModel partidos;
        TeamDetailViewModel summary;

        if (rPage == 1 && nPage == 1)
        {
            var firstPage = await _teamService.GetTeamSummaryAsync(
                slug, teamSlug, season, nextPage: 1, resultsPage: 1, pageSize: PartidosPageSize);
            if (firstPage == null) return NotFound();
            partidos = firstPage;
            summary = firstPage;
        }
        else
        {
            var recent = await _teamService.GetTeamSummaryAsync(
                slug, teamSlug, season, nextPage: 1, resultsPage: 1, pageSize: SummaryPageSize);
            if (recent == null) return NotFound();
            summary = recent;

            partidos = await _teamService.GetTeamSummaryAsync(
                slug, teamSlug, season, nPage, rPage, PartidosPageSize) ?? recent;
        }

        ViewBag.League = partidos.League ?? summary.League ?? await _leagueService.GetLeagueBySlugAsync(slug);
        ViewBag.Seasons = await _leagueService.GetLeagueMetaAsync(slug);
        ViewBag.V2ActiveNav = "ligas";
        ViewBag.V2TeamTab = activeTab;
        ViewBag.V2Summary = summary;
        ViewBag.TeamHonours = await _leagueService.GetTeamHonoursAsync(slug, teamSlug);
        await AttachProjectionAsync(slug, teamSlug, season, summary);
        if (summary.NextMatches.FirstOrDefault() is { } nextMatch)
            ViewBag.UpcomingPreview = await _previewService.BuildCardAsync(summary, nextMatch);

        return View("~/Views/V2/Team.cshtml", partidos);
    }

    private async Task AttachProjectionAsync(string slug, string teamSlug, string? season, TeamDetailViewModel summary)
    {
        if (string.IsNullOrWhiteSpace(season))
            return;
        var meta = ViewBag.Seasons as List<SeasonViewModel> ?? await _leagueService.GetLeagueMetaAsync(slug);
        var seasonMeta = meta?.FirstOrDefault(item => string.Equals(item.Slug, season, StringComparison.OrdinalIgnoreCase));
        var divisionName = summary.Standing?.DivisionName
            ?? summary.NextMatches.FirstOrDefault()?.DivisionName
            ?? summary.LastResults.FirstOrDefault()?.DivisionName;
        var division = seasonMeta?.Divisions.FirstOrDefault(item =>
            string.Equals(item.Name, divisionName, StringComparison.OrdinalIgnoreCase)
            || string.Equals(item.Slug, divisionName, StringComparison.OrdinalIgnoreCase));
        if (division == null)
            return;
        PredictionsPageViewModel? predictions;
        try
        {
            predictions = await _leagueService.GetPredictionsAsync(slug, season, division.Slug);
        }
        catch (Exception)
        {
            return;
        }
        var team = predictions?.Divisions.SelectMany(item => item.Teams)
            .FirstOrDefault(item => string.Equals(item.Team.Slug, teamSlug, StringComparison.OrdinalIgnoreCase));
        if (team == null || !predictions!.Divisions.Any(item => item.Published))
            return;
        ViewBag.Projection = team;
        ViewBag.ProjectionHref = LeagueLinks.Section(slug, "predicciones", season, division.Slug, teamSlug);
    }

    [HttpGet("{slug}/{teamSlug}/pagina")]
    public async Task<IActionResult> TeamMatchesPage(
        string slug,
        string teamSlug,
        [FromQuery] string? season,
        [FromQuery] int? resultadosPage,
        [FromQuery] int? proximosPage,
        [FromQuery] int? resultsPage,
        [FromQuery] int? nextPage)
    {
        if (IsReservedTeamSlug(teamSlug))
            return NotFound();

        var rPage = Math.Max(1, resultadosPage ?? resultsPage ?? 1);
        var nPage = Math.Max(1, proximosPage ?? nextPage ?? 1);

        var model = await _teamService.GetTeamSummaryAsync(
            slug, teamSlug, season, nPage, rPage, PartidosPageSize);
        if (model == null) return NotFound();

        return Json(new
        {
            nextMatches = model.NextMatches.Select(m => new
            {
                id = m.Id,
                slug = MatchSlugHelper.FromMatch(m),
                kickoff = m.Kickoff,
                status = m.Status,
                homeScore = m.HomeScore,
                awayScore = m.AwayScore,
                homeTeam = m.HomeTeam.Name,
                awayTeam = m.AwayTeam.Name,
                fieldName = m.FieldName
            }),
            lastResults = model.LastResults.Select(m => new
            {
                id = m.Id,
                slug = MatchSlugHelper.FromMatch(m),
                kickoff = m.Kickoff,
                status = m.Status,
                homeScore = m.HomeScore,
                awayScore = m.AwayScore,
                homeTeam = m.HomeTeam.Name,
                awayTeam = m.AwayTeam.Name,
                fieldName = m.FieldName
            }),
            nextMatchesPage = model.NextMatchesPage,
            nextMatchesTotal = model.NextMatchesTotal,
            nextMatchesTotalPages = model.NextMatchesTotalPages,
            lastResultsPage = model.LastResultsPage,
            lastResultsTotal = model.LastResultsTotal,
            lastResultsTotalPages = model.LastResultsTotalPages
        });
    }

    /// <summary>
    /// Fixture, standings, results and predictions open one division. A missing
    /// division is resolved in the browser from the pinned or last choice.
    /// The portada is left alone. Crawlers are sent to the first division.
    /// </summary>
    private IActionResult? MissingDivisionGate(
        string slug,
        LeagueViewModel league,
        List<SeasonViewModel> meta,
        string? season,
        string? division,
        string section,
        string tab,
        string label)
    {
        if (!string.IsNullOrWhiteSpace(division))
            return null;

        var selected = meta.FirstOrDefault(item =>
                           !string.IsNullOrWhiteSpace(season)
                           && string.Equals(item.Slug, season, StringComparison.OrdinalIgnoreCase))
            ?? meta.FirstOrDefault(item => item.IsActive)
            ?? meta.FirstOrDefault();
        var choices = selected?.Divisions
            .Select(item => item.Slug)
            .Where(item => !string.IsNullOrWhiteSpace(item))
            .ToList() ?? new List<string>();

        if (IsCrawler(Request.Headers.UserAgent) && choices.Count > 0)
        {
            var target = Url.Content(LeagueLinks.Section(slug, section, selected?.Slug, choices[0], Request.Query["equipo"]))!;
            return Redirect(target);
        }

        ViewBag.League = league;
        ViewBag.Seasons = meta;
        ViewBag.Division = "all";
        ViewBag.V2ActiveNav = "ligas";
        ViewBag.V2LeagueTab = tab;
        ViewBag.LeagueSlug = slug;
        ViewBag.SeasonName = selected?.Name;
        ViewBag.SeasonSlug = selected?.Slug;
        ViewBag.PageLabel = label;
        ViewBag.ResolveDivision = true;
        ViewBag.DivisionChoices = choices;
        ViewBag.DivisionGateSection = section;
        ViewData["Title"] = label + " · " + league.Name;
        ViewData["NoIndex"] = true;
        return View("~/Views/V2/League/_DivisionGate.cshtml");
    }

    private static bool IsCrawler(string? userAgent)
    {
        if (string.IsNullOrWhiteSpace(userAgent))
            return false;
        return userAgent.Contains("bot", StringComparison.OrdinalIgnoreCase)
            || userAgent.Contains("crawl", StringComparison.OrdinalIgnoreCase)
            || userAgent.Contains("spider", StringComparison.OrdinalIgnoreCase)
            || userAgent.Contains("slurp", StringComparison.OrdinalIgnoreCase);
    }

    private static string NormalizeTab(string? tab)
    {
        var t = (tab ?? "resumen").Trim().ToLowerInvariant();
        return t is "partidos" or "estadisticas" or "goleadores" ? t : "resumen";
    }

    /// <summary>
    /// Hero metrics are season-wide (all divisions), independent of the
    /// current tab or the division filter in the page body.
    /// </summary>
    private async Task ApplySeasonHeroStatsAsync(
        string slug,
        List<SeasonViewModel> meta,
        string? seasonSlug)
    {
        var selectedSeason = meta.FirstOrDefault(s =>
                                !string.IsNullOrWhiteSpace(seasonSlug)
                                && string.Equals(s.Slug, seasonSlug, StringComparison.OrdinalIgnoreCase))
            ?? meta.FirstOrDefault(s => s.IsActive)
            ?? meta.FirstOrDefault();
        var resolvedSlug = selectedSeason?.Slug ?? seasonSlug;

        var standingsTask = _leagueService.GetStandingsAsync(slug, resolvedSlug, null);
        var calendarTask = LoadFixtureCalendarAsync(slug, resolvedSlug, null);
        // Reuse LeagueNav when the action already built it; avoid a second champions/standings round-trip.
        Task<LeagueNavContext>? navTask = ViewBag.LeagueNav is LeagueNavContext
            ? null
            : BuildLeagueNavAsync(slug, meta, resolvedSlug, Request.Query["division"].ToString());

        if (navTask != null)
            await Task.WhenAll(standingsTask, calendarTask, navTask);
        else
            await Task.WhenAll(standingsTask, calendarTask);

        ViewBag.SeasonName ??= selectedSeason?.Name;
        ViewBag.SeasonSlug ??= selectedSeason?.Slug;
        ViewBag.LeagueHeroStats = LeagueHomeComposer.BuildHeroStats(
            selectedSeason?.Divisions?.Count ?? 0,
            LeagueHomeComposer.CountUniqueTeams(await standingsTask),
            await calendarTask);
        if (navTask != null)
            ViewBag.LeagueNav ??= await navTask;
    }

    private async Task<LeagueNavContext> BuildLeagueNavAsync(
        string slug,
        List<SeasonViewModel> meta,
        string? seasonSlug,
        string? division)
    {
        var season = meta.FirstOrDefault(s =>
                         !string.IsNullOrWhiteSpace(seasonSlug)
                         && string.Equals(s.Slug, seasonSlug, StringComparison.OrdinalIgnoreCase))
            ?? meta.FirstOrDefault(s => s.IsActive)
            ?? meta.FirstOrDefault();

        var hasStarted = false;
        var hasChampions = false;
        ChampionsPageViewModel? champions = null;

        if (season != null)
        {
            if (season.IsActive)
            {
                var standings = await _leagueService.GetStandingsAsync(slug, season.Slug, null);
                hasStarted = LeagueSectionNavigator.HasStarted(standings);
            }
            else
            {
                foreach (var year in LeagueSectionNavigator.CandidateSeasonYears(season))
                {
                    var page = await _leagueService.GetChampionsAsync(slug, year);
                    if (LeagueSectionNavigator.SeasonHasRegisteredChampions(season, page))
                    {
                        champions = page;
                        break;
                    }

                    champions ??= page;
                }

                hasChampions = LeagueSectionNavigator.SeasonHasRegisteredChampions(season, champions);
            }
        }

        return LeagueSectionNavigator.Build(
            slug,
            season,
            hasStarted,
            hasChampions,
            string.IsNullOrWhiteSpace(division) || division == "all" ? null : division,
            champions);
    }

    private static bool IsReservedTeamSlug(string teamSlug) =>
        teamSlug.Equals("tabla", StringComparison.OrdinalIgnoreCase) ||
        teamSlug.Equals("resultados", StringComparison.OrdinalIgnoreCase) ||
        teamSlug.Equals("partidos", StringComparison.OrdinalIgnoreCase) ||
        teamSlug.Equals("documentos", StringComparison.OrdinalIgnoreCase) ||
        teamSlug.Equals("posiciones", StringComparison.OrdinalIgnoreCase) ||
        teamSlug.Equals("fixture", StringComparison.OrdinalIgnoreCase) ||
        teamSlug.Equals("informacion", StringComparison.OrdinalIgnoreCase) ||
        teamSlug.Equals("simulador", StringComparison.OrdinalIgnoreCase) ||
        teamSlug.Equals("predicciones", StringComparison.OrdinalIgnoreCase) ||
        teamSlug.Equals("campeones", StringComparison.OrdinalIgnoreCase);
}
