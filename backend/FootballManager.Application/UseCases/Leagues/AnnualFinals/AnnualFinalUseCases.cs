using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FootballManager.Application.Exceptions;
using FootballManager.Application.Interfaces.Repositories;
using FootballManager.Application.UseCases.Leagues.LeagueChampions;
using FootballManager.Domain.Entities;

namespace FootballManager.Application.UseCases.Leagues.AnnualFinals
{
    public sealed class AnnualFinalTeamDto
    {
        public Guid TeamId { get; init; }
        public string TeamName { get; init; } = string.Empty;
        public string? LogoUrl { get; init; }
    }

    public sealed class AnnualFinalMatchDto
    {
        public Guid Id { get; init; }
        public Guid HomeTeamId { get; init; }
        public Guid AwayTeamId { get; init; }
        public DateOnly? MatchDate { get; init; }
        public string? StartTime { get; init; }
        public Guid? FieldId { get; init; }
        public string? FieldName { get; init; }
        public int? HomeGoals { get; init; }
        public int? AwayGoals { get; init; }
        public int? HomePenalties { get; init; }
        public int? AwayPenalties { get; init; }
        public Guid? WinnerTeamId { get; init; }
    }

    public sealed class AnnualFinalDivisionDto
    {
        public int Year { get; init; }
        public string DivisionName { get; init; } = string.Empty;
        public string DivisionKey { get; init; } = string.Empty;
        public Guid? DivisionId { get; init; }
        public AnnualFinalTeamDto Apertura { get; init; } = new();
        public AnnualFinalTeamDto Clausura { get; init; } = new();
        public bool SameChampion { get; init; }
        public AnnualFinalMatchDto? Match { get; init; }
        public AnnualFinalTeamDto? Winner { get; init; }
    }

    public sealed class AnnualFinalBoardDto
    {
        public bool HasAnnualFinal { get; init; }
        public int? Year { get; init; }
        public IReadOnlyList<int> Years { get; init; } = Array.Empty<int>();
        public IReadOnlyList<AnnualFinalDivisionDto> Divisions { get; init; } = Array.Empty<AnnualFinalDivisionDto>();
    }

    public sealed class SaveAnnualFinalRequest
    {
        public Guid LeagueId { get; set; }
        public Guid UserId { get; set; }
        public int Year { get; set; }
        public string DivisionName { get; set; } = string.Empty;
        public Guid? HomeTeamId { get; set; }
        public DateOnly? MatchDate { get; set; }
        public TimeOnly? StartTime { get; set; }
        public Guid? FieldId { get; set; }
        public int? HomeGoals { get; set; }
        public int? AwayGoals { get; set; }
        public int? HomePenalties { get; set; }
        public int? AwayPenalties { get; set; }
    }

    public interface IGetAnnualFinalBoardUseCase
    {
        Task<AnnualFinalBoardDto> ExecuteAsync(Guid leagueId, Guid userId, int? year, CancellationToken cancellationToken = default);
    }

    public interface ISaveAnnualFinalUseCase
    {
        Task<AnnualFinalDivisionDto> ExecuteAsync(SaveAnnualFinalRequest request, CancellationToken cancellationToken = default);
    }

    public sealed class GetAnnualFinalBoardUseCase : IGetAnnualFinalBoardUseCase
    {
        private readonly ILeagueRepository _leagues;
        private readonly ILeagueChampionRepository _champions;
        private readonly ILeagueAnnualFinalRepository _finals;
        private readonly IUserLeagueRepository _userLeagues;

        public GetAnnualFinalBoardUseCase(
            ILeagueRepository leagues,
            ILeagueChampionRepository champions,
            ILeagueAnnualFinalRepository finals,
            IUserLeagueRepository userLeagues)
        {
            _leagues = leagues;
            _champions = champions;
            _finals = finals;
            _userLeagues = userLeagues;
        }

        public async Task<AnnualFinalBoardDto> ExecuteAsync(Guid leagueId, Guid userId, int? year, CancellationToken cancellationToken = default)
        {
            await EnsureMemberAsync(_userLeagues, userId, leagueId, cancellationToken);
            var league = await _leagues.GetByIdAsync(leagueId, cancellationToken)
                ?? throw new KeyNotFoundException("No se encontró la liga.");

            if (!league.HasAnnualFinal)
            {
                return new AnnualFinalBoardDto { HasAnnualFinal = false, Year = year };
            }

            var titles = await _champions.ListAsync(leagueId, new LeagueChampionListFilter(), cancellationToken);
            var pairings = AnnualFinalBoard.Pair(ToSources(titles));
            var years = pairings.Select(p => p.Year).Distinct().OrderByDescending(y => y).ToList();
            var selectedYear = year ?? years.FirstOrDefault();
            var finals = await _finals.ListAsync(leagueId, cancellationToken);

            var divisions = pairings
                .Where(p => selectedYear == 0 || p.Year == selectedYear)
                .Select(p => ToDivision(p, finals.FirstOrDefault(f => f.Year == p.Year && f.DivisionKey == p.DivisionKey)))
                .ToList();

            return new AnnualFinalBoardDto
            {
                HasAnnualFinal = true,
                Year = selectedYear == 0 ? null : selectedYear,
                Years = years,
                Divisions = divisions,
            };
        }

        internal static List<AnnualTitleSource> ToSources(IEnumerable<LeagueChampion> titles)
        {
            return titles.Select(title => new AnnualTitleSource(
                title.Year,
                title.ChampionshipName,
                title.DivisionName,
                title.DivisionId,
                new AnnualTitleSide(
                    title.TeamId,
                    title.Team?.CompetitionName ?? string.Empty,
                    title.Team?.EffectiveLogoUrl))).ToList();
        }

        internal static AnnualFinalDivisionDto ToDivision(AnnualPairing pairing, LeagueAnnualFinal? final)
        {
            AnnualFinalTeamDto? winner = null;
            if (pairing.SameChampion)
            {
                winner = ToTeam(pairing.Apertura);
            }
            else if (final != null && final.MatchesPairing(pairing.Apertura.TeamId, pairing.Clausura.TeamId) && final.WinnerTeamId() is Guid winnerId)
            {
                winner = winnerId == pairing.Apertura.TeamId ? ToTeam(pairing.Apertura) : ToTeam(pairing.Clausura);
            }

            return new AnnualFinalDivisionDto
            {
                Year = pairing.Year,
                DivisionName = pairing.DivisionName,
                DivisionKey = pairing.DivisionKey,
                DivisionId = pairing.DivisionId,
                Apertura = ToTeam(pairing.Apertura),
                Clausura = ToTeam(pairing.Clausura),
                SameChampion = pairing.SameChampion,
                Match = final == null || !final.MatchesPairing(pairing.Apertura.TeamId, pairing.Clausura.TeamId) ? null : new AnnualFinalMatchDto
                {
                    Id = final.Id,
                    HomeTeamId = final.HomeTeamId,
                    AwayTeamId = final.AwayTeamId,
                    MatchDate = final.MatchDate,
                    StartTime = final.StartTime?.ToString("HH:mm"),
                    FieldId = final.FieldId,
                    FieldName = final.Field?.Name,
                    HomeGoals = final.HomeGoals,
                    AwayGoals = final.AwayGoals,
                    HomePenalties = final.HomePenalties,
                    AwayPenalties = final.AwayPenalties,
                    WinnerTeamId = final.WinnerTeamId(),
                },
                Winner = winner,
            };
        }

        private static AnnualFinalTeamDto ToTeam(AnnualTitleSide side) => new()
        {
            TeamId = side.TeamId,
            TeamName = side.TeamName,
            LogoUrl = side.LogoUrl,
        };

        internal static async Task EnsureMemberAsync(IUserLeagueRepository userLeagues, Guid userId, Guid leagueId, CancellationToken cancellationToken)
        {
            if (!await userLeagues.IsUserInLeagueAsync(userId, leagueId, cancellationToken))
                throw new ForbiddenAccessException("No tenés acceso a esta liga.");
        }
    }

    public sealed class SaveAnnualFinalUseCase : ISaveAnnualFinalUseCase
    {
        private readonly ILeagueRepository _leagues;
        private readonly ITeamRepository _teams;
        private readonly IFieldRepository _fields;
        private readonly ILeagueChampionRepository _champions;
        private readonly ILeagueAnnualFinalRepository _finals;
        private readonly IUserLeagueRepository _userLeagues;
        private readonly IUnitOfWork _unitOfWork;

        public SaveAnnualFinalUseCase(
            ILeagueRepository leagues,
            ITeamRepository teams,
            IFieldRepository fields,
            ILeagueChampionRepository champions,
            ILeagueAnnualFinalRepository finals,
            IUserLeagueRepository userLeagues,
            IUnitOfWork unitOfWork)
        {
            _leagues = leagues;
            _teams = teams;
            _fields = fields;
            _champions = champions;
            _finals = finals;
            _userLeagues = userLeagues;
            _unitOfWork = unitOfWork;
        }

        public async Task<AnnualFinalDivisionDto> ExecuteAsync(SaveAnnualFinalRequest request, CancellationToken cancellationToken = default)
        {
            await GetAnnualFinalBoardUseCase.EnsureMemberAsync(_userLeagues, request.UserId, request.LeagueId, cancellationToken);
            var league = await _leagues.GetByIdAsync(request.LeagueId, cancellationToken)
                ?? throw new KeyNotFoundException("No se encontró la liga.");
            if (!league.HasAnnualFinal)
                throw new BusinessException("Esta liga no tiene partido anual.");

            var divisionKey = AnnualFinalBoard.DivisionKey(request.DivisionName);
            if (string.IsNullOrEmpty(divisionKey))
                throw new BusinessException("La división es obligatoria.");

            var titles = await _champions.ListAsync(request.LeagueId, new LeagueChampionListFilter { Year = request.Year }, cancellationToken);
            var pairing = AnnualFinalBoard.Pair(GetAnnualFinalBoardUseCase.ToSources(titles))
                .FirstOrDefault(p => p.Year == request.Year && p.DivisionKey == divisionKey)
                ?? throw new BusinessException("Todavía no están los campeones de Apertura y Clausura de esa división.");

            if (pairing.SameChampion)
            {
                await SyncAnnualChampionAsync(league, pairing, pairing.Apertura.TeamId, request.MatchDate, cancellationToken);
                await _unitOfWork.SaveChangesAsync(cancellationToken);
                return GetAnnualFinalBoardUseCase.ToDivision(pairing, null);
            }

            if (request.HomeGoals.HasValue != request.AwayGoals.HasValue)
                throw new BusinessException("Cargá los dos goles, o dejá el resultado vacío.");
            if (request.HomeGoals is < 0 || request.AwayGoals is < 0)
                throw new BusinessException("Los goles no pueden ser negativos.");
            if (request.HomePenalties.HasValue != request.AwayPenalties.HasValue)
                throw new BusinessException("Cargá los dos penales, o dejalos vacíos.");
            if (request.HomePenalties is < 0 || request.AwayPenalties is < 0)
                throw new BusinessException("Los penales no pueden ser negativos.");
            if (request.HomePenalties.HasValue && (!request.HomeGoals.HasValue || request.HomeGoals != request.AwayGoals))
                throw new BusinessException("Los penales solo se cargan si el partido terminó empatado.");
            if (request.HomePenalties.HasValue && request.HomePenalties == request.AwayPenalties)
                throw new BusinessException("Los penales tienen que definir un ganador.");

            var homeTeamId = request.HomeTeamId ?? pairing.Apertura.TeamId;
            if (homeTeamId != pairing.Apertura.TeamId && homeTeamId != pairing.Clausura.TeamId)
                throw new BusinessException("El local tiene que ser uno de los dos campeones.");
            var awayTeamId = homeTeamId == pairing.Apertura.TeamId ? pairing.Clausura.TeamId : pairing.Apertura.TeamId;

            if (request.FieldId.HasValue)
            {
                var field = await _fields.GetByIdAsync(request.FieldId.Value, cancellationToken);
                if (field == null || field.LeagueId != request.LeagueId || field.DeletedAt != null)
                    throw new BusinessException("La cancha no pertenece a esta liga.");
            }

            var final = await _finals.FindAsync(request.LeagueId, request.Year, divisionKey, cancellationToken);
            if (final == null)
            {
                final = new LeagueAnnualFinal(league, request.Year, pairing.DivisionName, pairing.DivisionKey, pairing.DivisionId);
                await _finals.AddAsync(final, cancellationToken);
            }

            final.Schedule(
                pairing.Apertura.TeamId,
                pairing.Clausura.TeamId,
                homeTeamId,
                awayTeamId,
                request.MatchDate,
                request.StartTime,
                request.FieldId,
                request.HomeGoals,
                request.AwayGoals,
                request.HomeGoals.HasValue && request.HomeGoals == request.AwayGoals ? request.HomePenalties : null,
                request.HomeGoals.HasValue && request.HomeGoals == request.AwayGoals ? request.AwayPenalties : null);

            await SyncAnnualChampionAsync(league, pairing, final.WinnerTeamId(), request.MatchDate, cancellationToken);
            await _unitOfWork.SaveChangesAsync(cancellationToken);

            var saved = await _finals.FindAsync(request.LeagueId, request.Year, divisionKey, cancellationToken);
            return GetAnnualFinalBoardUseCase.ToDivision(pairing, saved);
        }

        private async Task SyncAnnualChampionAsync(
            League league,
            AnnualPairing pairing,
            Guid? winnerTeamId,
            DateOnly? wonAt,
            CancellationToken cancellationToken)
        {
            var identity = LeagueChampion.BuildIdentityKey(pairing.Year, AnnualFinalBoard.AnnualName, pairing.DivisionName);
            var existing = (await _champions.ListAsync(league.Id, new LeagueChampionListFilter
            {
                Year = pairing.Year,
                Championship = AnnualFinalBoard.AnnualName,
                Division = pairing.DivisionName,
            }, cancellationToken)).FirstOrDefault(c => c.IdentityKey == identity);

            if (!winnerTeamId.HasValue)
            {
                if (existing != null)
                {
                    var tracked = await _champions.GetByIdAsync(existing.Id, cancellationToken);
                    if (tracked != null && tracked.Photos.All(photo => photo.DeletedAt != null))
                        tracked.SoftDeleteWithPhotos();
                }
                return;
            }

            var team = await _teams.GetByIdAsync(winnerTeamId.Value, cancellationToken)
                ?? throw new BusinessException("No se encontró el equipo campeón.");
            if (team.LeagueId != league.Id)
                throw new BusinessException("El campeón no pertenece a esta liga.");

            if (existing == null)
            {
                var champion = new LeagueChampion(
                    league,
                    team,
                    pairing.Year,
                    AnnualFinalBoard.AnnualName,
                    pairing.DivisionName,
                    seasonId: null,
                    divisionId: pairing.DivisionId,
                    wonAt: wonAt);
                await _champions.AddAsync(champion, cancellationToken);
                return;
            }

            var current = await _champions.GetByIdAsync(existing.Id, cancellationToken)
                ?? throw new KeyNotFoundException("No se encontró el campeón anual.");
            current.Update(team, pairing.Year, AnnualFinalBoard.AnnualName, pairing.DivisionName, null, pairing.DivisionId, wonAt, current.Notes);
        }
    }
}
