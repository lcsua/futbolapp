using System;
using System.Security.Claims;
using System.Threading;
using System.Threading.Tasks;
using FootballManager.Application.UseCases.Leagues.AnnualFinals;
using Microsoft.AspNetCore.Mvc;

namespace FootballManager.Api.Controllers
{
    [ApiController]
    [Route("api/leagues/{leagueId}/annual-finals")]
    public class LeagueAnnualFinalsController : ControllerBase
    {
        private readonly IGetAnnualFinalBoardUseCase _getBoard;
        private readonly ISaveAnnualFinalUseCase _save;

        public LeagueAnnualFinalsController(IGetAnnualFinalBoardUseCase getBoard, ISaveAnnualFinalUseCase save)
        {
            _getBoard = getBoard;
            _save = save;
        }

        [HttpGet]
        public async Task<IActionResult> GetBoard([FromRoute] Guid leagueId, [FromQuery] int? year, CancellationToken cancellationToken)
        {
            var userId = GetUserId();
            if (userId == Guid.Empty) return Unauthorized();
            var board = await _getBoard.ExecuteAsync(leagueId, userId, year, cancellationToken);
            return Ok(board);
        }

        [HttpPut]
        public async Task<IActionResult> Save([FromRoute] Guid leagueId, [FromBody] SaveAnnualFinalBody body, CancellationToken cancellationToken)
        {
            var userId = GetUserId();
            if (userId == Guid.Empty) return Unauthorized();

            var saved = await _save.ExecuteAsync(new SaveAnnualFinalRequest
            {
                LeagueId = leagueId,
                UserId = userId,
                Year = body.Year,
                DivisionName = body.DivisionName ?? string.Empty,
                HomeTeamId = body.HomeTeamId,
                MatchDate = body.MatchDate,
                StartTime = body.StartTime,
                FieldId = body.FieldId,
                HomeGoals = body.HomeGoals,
                AwayGoals = body.AwayGoals,
                HomePenalties = body.HomePenalties,
                AwayPenalties = body.AwayPenalties,
            }, cancellationToken);

            return Ok(saved);
        }

        private Guid GetUserId()
        {
            var raw = User.FindFirstValue(ClaimTypes.NameIdentifier);
            return Guid.TryParse(raw, out var id) ? id : Guid.Empty;
        }
    }

    public class SaveAnnualFinalBody
    {
        public int Year { get; set; }
        public string? DivisionName { get; set; }
        public Guid? HomeTeamId { get; set; }
        public DateOnly? MatchDate { get; set; }
        public TimeOnly? StartTime { get; set; }
        public Guid? FieldId { get; set; }
        public int? HomeGoals { get; set; }
        public int? AwayGoals { get; set; }
        public int? HomePenalties { get; set; }
        public int? AwayPenalties { get; set; }
    }
}
