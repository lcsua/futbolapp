using System;
using FootballManager.Domain.Common;

namespace FootballManager.Domain.Entities
{
    public class LeagueAnnualFinal : Entity
    {
        public Guid LeagueId { get; private set; }
        public virtual League League { get; private set; } = null!;
        public int Year { get; private set; }
        public string DivisionName { get; private set; } = string.Empty;
        public string DivisionKey { get; private set; } = string.Empty;
        public Guid? DivisionId { get; private set; }
        public Guid AperturaTeamId { get; private set; }
        public Guid ClausuraTeamId { get; private set; }
        public Guid HomeTeamId { get; private set; }
        public Guid AwayTeamId { get; private set; }
        public DateOnly? MatchDate { get; private set; }
        public TimeOnly? StartTime { get; private set; }
        public Guid? FieldId { get; private set; }
        public virtual Field? Field { get; private set; }
        public int? HomeGoals { get; private set; }
        public int? AwayGoals { get; private set; }
        public int? HomePenalties { get; private set; }
        public int? AwayPenalties { get; private set; }

        protected LeagueAnnualFinal() { }

        public LeagueAnnualFinal(League league, int year, string divisionName, string divisionKey, Guid? divisionId)
        {
            League = league ?? throw new ArgumentNullException(nameof(league));
            LeagueId = league.Id;
            Year = year;
            DivisionName = divisionName;
            DivisionKey = divisionKey;
            DivisionId = divisionId;
        }

        public void Schedule(
            Guid aperturaTeamId,
            Guid clausuraTeamId,
            Guid homeTeamId,
            Guid awayTeamId,
            DateOnly? matchDate,
            TimeOnly? startTime,
            Guid? fieldId,
            int? homeGoals,
            int? awayGoals,
            int? homePenalties,
            int? awayPenalties)
        {
            AperturaTeamId = aperturaTeamId;
            ClausuraTeamId = clausuraTeamId;
            HomeTeamId = homeTeamId;
            AwayTeamId = awayTeamId;
            MatchDate = matchDate;
            StartTime = startTime;
            FieldId = fieldId;
            HomeGoals = homeGoals;
            AwayGoals = awayGoals;
            HomePenalties = homePenalties;
            AwayPenalties = awayPenalties;
            UpdateTimestamp();
        }

        public bool MatchesPairing(Guid aperturaTeamId, Guid clausuraTeamId)
            => AperturaTeamId == aperturaTeamId && ClausuraTeamId == clausuraTeamId;

        public void ClearResult()
        {
            if (HomeGoals == null && AwayGoals == null && HomePenalties == null && AwayPenalties == null)
                return;

            HomeGoals = null;
            AwayGoals = null;
            HomePenalties = null;
            AwayPenalties = null;
            UpdateTimestamp();
        }

        public Guid? WinnerTeamId()
        {
            if (!HomeGoals.HasValue || !AwayGoals.HasValue)
                return null;
            if (HomeGoals != AwayGoals)
                return HomeGoals > AwayGoals ? HomeTeamId : AwayTeamId;
            if (!HomePenalties.HasValue || !AwayPenalties.HasValue || HomePenalties == AwayPenalties)
                return null;
            return HomePenalties > AwayPenalties ? HomeTeamId : AwayTeamId;
        }
    }
}
