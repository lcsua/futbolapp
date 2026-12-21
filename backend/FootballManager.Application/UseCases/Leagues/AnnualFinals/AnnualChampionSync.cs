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
    public interface IAnnualChampionSync
    {
        Task ReconcileAfterSourceChangeAsync(
            Guid leagueId,
            Guid championId,
            int? previousYear,
            string? previousChampionship,
            string? previousDivision,
            LeagueChampion? current,
            CancellationToken cancellationToken = default);

        Task PublishAsync(
            League league,
            AnnualPairing pairing,
            Guid? winnerTeamId,
            DateOnly? wonAt,
            CancellationToken cancellationToken = default);
    }

    public sealed class AnnualChampionSync : IAnnualChampionSync
    {
        private readonly ILeagueChampionRepository _champions;
        private readonly ILeagueAnnualFinalRepository _finals;
        private readonly ITeamRepository _teams;

        public AnnualChampionSync(
            ILeagueChampionRepository champions,
            ILeagueAnnualFinalRepository finals,
            ITeamRepository teams)
        {
            _champions = champions;
            _finals = finals;
            _teams = teams;
        }

        public async Task ReconcileAfterSourceChangeAsync(
            Guid leagueId,
            Guid championId,
            int? previousYear,
            string? previousChampionship,
            string? previousDivision,
            LeagueChampion? current,
            CancellationToken cancellationToken = default)
        {
            var keys = new HashSet<(int Year, string DivisionKey)>();
            AddSourceKey(keys, previousYear, previousChampionship, previousDivision);
            if (current != null && current.DeletedAt == null)
                AddSourceKey(keys, current.Year, current.ChampionshipName, current.DivisionName);
            if (keys.Count == 0)
                return;

            var titles = await LoadOverlayAsync(leagueId, championId, current, cancellationToken);
            foreach (var key in keys)
                await ReconcileKeyAsync(leagueId, key.Year, key.DivisionKey, titles, cancellationToken);
        }

        public async Task PublishAsync(
            League league,
            AnnualPairing pairing,
            Guid? winnerTeamId,
            DateOnly? wonAt,
            CancellationToken cancellationToken = default)
        {
            var identity = LeagueChampion.BuildIdentityKey(pairing.Year, AnnualFinalBoard.AnnualName, pairing.DivisionName);
            var existing = await FindAnnualAsync(league.Id, pairing.Year, pairing.DivisionKey, identity, cancellationToken);

            if (!winnerTeamId.HasValue)
            {
                if (existing != null && existing.DeletedAt == null)
                    existing.SoftDelete();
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

            if (existing.DeletedAt != null)
                existing.Restore();

            existing.Update(team, pairing.Year, AnnualFinalBoard.AnnualName, pairing.DivisionName, null, pairing.DivisionId, wonAt, existing.Notes);
        }

        public static Guid? CurrentWinner(AnnualPairing? pairing, LeagueAnnualFinal? final)
        {
            if (pairing == null)
                return null;
            if (pairing.SameChampion)
                return pairing.Apertura.TeamId;
            if (final != null && final.MatchesPairing(pairing.Apertura.TeamId, pairing.Clausura.TeamId))
                return final.WinnerTeamId();
            return null;
        }

        public static List<LeagueChampion> VisibleTitles(
            IReadOnlyList<LeagueChampion> titles,
            IReadOnlyList<LeagueAnnualFinal> finals)
        {
            var sources = titles.Select(title => new AnnualTitleSource(
                title.Year,
                title.ChampionshipName,
                title.DivisionName,
                title.DivisionId,
                new AnnualTitleSide(title.TeamId, title.Team?.CompetitionName ?? string.Empty, title.Team?.EffectiveLogoUrl))).ToList();
            var pairings = AnnualFinalBoard.Pair(sources);

            return titles.Where(title =>
            {
                if (!AnnualFinalBoard.IsAnnual(title.ChampionshipName))
                    return true;

                var divisionKey = AnnualFinalBoard.DivisionKey(title.DivisionName);
                var pairing = pairings.FirstOrDefault(pair => pair.Year == title.Year && pair.DivisionKey == divisionKey);
                var final = finals.FirstOrDefault(item => item.Year == title.Year && item.DivisionKey == divisionKey);
                if (pairing == null && final == null)
                    return true;

                return CurrentWinner(pairing, final) == title.TeamId;
            }).ToList();
        }

        private async Task ReconcileKeyAsync(
            Guid leagueId,
            int year,
            string divisionKey,
            List<LeagueChampion> titles,
            CancellationToken cancellationToken)
        {
            var pairing = AnnualFinalBoard.Pair(GetAnnualFinalBoardUseCase.ToSources(titles))
                .FirstOrDefault(pair => pair.Year == year && pair.DivisionKey == divisionKey);
            var final = await _finals.FindAsync(leagueId, year, divisionKey, cancellationToken);
            if (final != null && (pairing == null || !final.MatchesPairing(pairing.Apertura.TeamId, pairing.Clausura.TeamId)))
                final.ClearResult();

            var winner = CurrentWinner(pairing, final);
            var annuals = titles
                .Where(title => title.Year == year
                    && AnnualFinalBoard.IsAnnual(title.ChampionshipName)
                    && AnnualFinalBoard.DivisionKey(title.DivisionName) == divisionKey)
                .ToList();

            foreach (var annual in annuals)
            {
                if (winner.HasValue && annual.TeamId == winner.Value)
                    continue;

                var tracked = annual.DeletedAt == null
                    ? await _champions.GetByIdAsync(annual.Id, cancellationToken)
                    : null;
                tracked?.SoftDelete();
            }
        }

        private async Task<List<LeagueChampion>> LoadOverlayAsync(
            Guid leagueId,
            Guid championId,
            LeagueChampion? current,
            CancellationToken cancellationToken)
        {
            var titles = await _champions.ListAsync(leagueId, new LeagueChampionListFilter(), cancellationToken);
            titles.RemoveAll(title => title.Id == championId);
            if (current != null && current.DeletedAt == null)
                titles.Add(current);
            return titles;
        }

        private async Task<LeagueChampion?> FindAnnualAsync(
            Guid leagueId,
            int year,
            string divisionKey,
            string identity,
            CancellationToken cancellationToken)
        {
            var active = (await _champions.ListAsync(leagueId, new LeagueChampionListFilter { Year = year }, cancellationToken))
                .FirstOrDefault(title => AnnualFinalBoard.IsAnnual(title.ChampionshipName)
                    && AnnualFinalBoard.DivisionKey(title.DivisionName) == divisionKey);
            if (active != null)
                return await _champions.GetByIdAsync(active.Id, cancellationToken);

            return await _champions.FindByIdentityIncludingDeletedAsync(leagueId, identity, cancellationToken);
        }

        private static void AddSourceKey(
            HashSet<(int Year, string DivisionKey)> keys,
            int? year,
            string? championship,
            string? division)
        {
            if (!year.HasValue)
                return;
            if (!AnnualFinalBoard.IsApertura(championship) && !AnnualFinalBoard.IsClausura(championship))
                return;

            var divisionKey = AnnualFinalBoard.DivisionKey(division);
            if (string.IsNullOrEmpty(divisionKey))
                return;

            keys.Add((year.Value, divisionKey));
        }
    }
}
