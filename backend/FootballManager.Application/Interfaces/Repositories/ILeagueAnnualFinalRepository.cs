using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using FootballManager.Domain.Entities;

namespace FootballManager.Application.Interfaces.Repositories
{
    public interface ILeagueAnnualFinalRepository
    {
        Task<List<LeagueAnnualFinal>> ListAsync(Guid leagueId, CancellationToken cancellationToken = default);
        Task<LeagueAnnualFinal?> FindAsync(Guid leagueId, int year, string divisionKey, CancellationToken cancellationToken = default);
        Task AddAsync(LeagueAnnualFinal final, CancellationToken cancellationToken = default);
    }
}
