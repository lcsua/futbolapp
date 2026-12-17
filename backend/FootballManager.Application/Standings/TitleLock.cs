using System;
using System.Collections.Generic;

namespace FootballManager.Application.Standings
{
    public readonly record struct TitleLockTeam(Guid TeamId, int Position, int Points, int Remaining);

    /// <summary>
    /// Marks the team whose first place can no longer change.
    /// While matches remain, that means every rival's ceiling (points plus three per pending match)
    /// stays below the leader. A tie is still open because the tie-break can move the row.
    /// When nobody has a match left, the official first place is final.
    /// </summary>
    public static class TitleLock
    {
        public const int WinPoints = 3;

        public static bool IsPending(string? status, bool hasResult)
        {
            if (string.Equals(status, "CANCELLED", StringComparison.OrdinalIgnoreCase))
                return false;
            // PLAYED is a result that does not enter the table, same as GetStandingsUseCase.
            if (string.Equals(status, "PLAYED", StringComparison.OrdinalIgnoreCase) && hasResult)
                return false;
            if (string.Equals(status, "COMPLETED", StringComparison.OrdinalIgnoreCase) && hasResult)
                return false;
            return true;
        }

        /// <summary>
        /// Teams that only have scheduled matches never appear in the table.
        /// They still start from zero and can catch the leader, so the lock has to see them.
        /// </summary>
        public static List<TitleLockTeam> WithAbsentChallengers(
            IReadOnlyList<TitleLockTeam> table,
            IReadOnlyDictionary<Guid, int>? pendingByTeam)
        {
            var teams = new List<TitleLockTeam>(table ?? Array.Empty<TitleLockTeam>());
            if (pendingByTeam == null || pendingByTeam.Count == 0)
                return teams;

            var known = new HashSet<Guid>();
            foreach (var team in teams)
                known.Add(team.TeamId);

            foreach (var pending in pendingByTeam)
            {
                if (pending.Key == Guid.Empty || pending.Value <= 0 || known.Contains(pending.Key))
                    continue;
                teams.Add(new TitleLockTeam(pending.Key, 0, 0, pending.Value));
            }

            return teams;
        }

        public static HashSet<Guid> SecuredIds(IReadOnlyList<TitleLockTeam> teams)
        {
            var secured = new HashSet<Guid>();
            if (teams == null || teams.Count < 2)
                return secured;

            if (!HasPending(teams))
            {
                var first = int.MaxValue;
                foreach (var team in teams)
                {
                    if (team.Position > 0 && team.Position < first)
                        first = team.Position;
                }

                if (first == int.MaxValue)
                    return secured;

                foreach (var team in teams)
                {
                    if (team.Position == first)
                        secured.Add(team.TeamId);
                }

                return secured;
            }

            foreach (var team in teams)
            {
                if (IsStrictlyClear(team, teams))
                    secured.Add(team.TeamId);
            }

            return secured;
        }

        private static bool HasPending(IReadOnlyList<TitleLockTeam> teams)
        {
            foreach (var team in teams)
            {
                if (team.Remaining > 0)
                    return true;
            }

            return false;
        }

        private static bool IsStrictlyClear(TitleLockTeam team, IReadOnlyList<TitleLockTeam> teams)
        {
            foreach (var other in teams)
            {
                if (other.TeamId == team.TeamId)
                    continue;
                var ceiling = other.Points + WinPoints * Math.Max(0, other.Remaining);
                if (ceiling >= team.Points)
                    return false;
            }

            return true;
        }
    }
}
