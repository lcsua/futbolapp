using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using FootballManager.Application.Interfaces.Repositories;
using FootballManager.Domain.Entities;
using FootballManager.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace FootballManager.Infrastructure.Repositories
{
    public class LeagueAnnualFinalRepository : ILeagueAnnualFinalRepository
    {
        private readonly FootballManagerDbContext _context;

        public LeagueAnnualFinalRepository(FootballManagerDbContext context)
        {
            _context = context ?? throw new ArgumentNullException(nameof(context));
        }

        public async Task<List<LeagueAnnualFinal>> ListAsync(Guid leagueId, CancellationToken cancellationToken = default)
        {
            return await _context.LeagueAnnualFinals
                .AsNoTracking()
                .Include(f => f.Field)
                .Where(f => f.LeagueId == leagueId && f.DeletedAt == null)
                .ToListAsync(cancellationToken);
        }

        public async Task<LeagueAnnualFinal?> FindAsync(Guid leagueId, int year, string divisionKey, CancellationToken cancellationToken = default)
        {
            return await _context.LeagueAnnualFinals
                .FirstOrDefaultAsync(
                    f => f.LeagueId == leagueId && f.Year == year && f.DivisionKey == divisionKey && f.DeletedAt == null,
                    cancellationToken);
        }

        public async Task AddAsync(LeagueAnnualFinal final, CancellationToken cancellationToken = default)
        {
            await _context.LeagueAnnualFinals.AddAsync(final, cancellationToken);
        }
    }
}
