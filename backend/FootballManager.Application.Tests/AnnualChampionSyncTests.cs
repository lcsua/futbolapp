using FootballManager.Application.Interfaces.Repositories;
using FootballManager.Application.UseCases.Leagues.AnnualFinals;
using FootballManager.Application.UseCases.Leagues.LeagueChampions;
using FootballManager.Domain.Entities;

namespace FootballManager.Application.Tests;

public class AnnualChampionSyncTests
{
    [Fact]
    public async Task Changing_a_clausura_champion_deactivates_the_annual_title_and_clears_the_final()
    {
        var ctx = AnnualSyncContext.CreatePublishedFinal();
        var replacement = ctx.AddTeam("Nuevo");
        ctx.Clausura.Update(replacement, 2026, "Clausura", "Primera", null, null, null, null);

        await ctx.Sync.ReconcileAfterSourceChangeAsync(
            ctx.League.Id,
            ctx.Clausura.Id,
            2026,
            "Clausura",
            "Primera",
            ctx.Clausura);

        Assert.NotNull(ctx.Annual.DeletedAt);
        Assert.Null(ctx.Final.HomeGoals);
        Assert.Null(ctx.Final.AwayGoals);
        Assert.Null(ctx.Annual.Photos.Single().DeletedAt);
    }

    [Fact]
    public async Task Deleting_an_apertura_champion_deactivates_the_annual_title()
    {
        var ctx = AnnualSyncContext.CreatePublishedFinal();
        ctx.Apertura.SoftDeleteWithPhotos();

        await ctx.Sync.ReconcileAfterSourceChangeAsync(
            ctx.League.Id,
            ctx.Apertura.Id,
            2026,
            "Apertura",
            "Primera",
            ctx.Apertura);

        Assert.NotNull(ctx.Annual.DeletedAt);
        Assert.Null(ctx.Final.WinnerTeamId());
    }

    [Fact]
    public async Task Clearing_the_final_result_deactivates_an_annual_title_that_has_photos()
    {
        var ctx = AnnualSyncContext.CreatePublishedFinal();
        var pairing = AnnualFinalBoard.Pair(GetAnnualFinalBoardUseCase.ToSources(ctx.Champions.Where(c => c.DeletedAt == null))).Single();

        await ctx.Sync.PublishAsync(ctx.League, pairing, winnerTeamId: null, wonAt: null);

        Assert.NotNull(ctx.Annual.DeletedAt);
        Assert.Null(ctx.Annual.Photos.Single().DeletedAt);
    }

    [Fact]
    public async Task Publishing_the_same_winner_again_restores_the_annual_title_and_its_gallery()
    {
        var ctx = AnnualSyncContext.CreatePublishedFinal();
        var pairing = AnnualFinalBoard.Pair(GetAnnualFinalBoardUseCase.ToSources(ctx.Champions.Where(c => c.DeletedAt == null))).Single();
        await ctx.Sync.PublishAsync(ctx.League, pairing, winnerTeamId: null, wonAt: null);

        await ctx.Sync.PublishAsync(ctx.League, pairing, ctx.Winner.Id, new DateOnly(2026, 12, 20));

        Assert.Null(ctx.Annual.DeletedAt);
        Assert.Equal(ctx.Winner.Id, ctx.Annual.TeamId);
        Assert.Null(ctx.Annual.Photos.Single().DeletedAt);
    }

    [Fact]
    public void A_stale_annual_title_is_hidden_when_the_pairing_or_result_no_longer_holds()
    {
        var league = new League("Liga Test", "AR", "liga-stale");
        var apertura = new Team(league, "Balak", "balak");
        var clausura = new Team(league, "Puesto Viejo", "puesto-viejo");
        var titles = new List<LeagueChampion>
        {
            new(league, apertura, 2026, "Apertura", "Primera"),
            new(league, clausura, 2026, "Clausura", "Primera"),
            new(league, apertura, 2026, "Anual", "Primera"),
            new(league, apertura, 1998, "Anual", "Histórica"),
        };
        var final = new LeagueAnnualFinal(league, 2026, "Primera", AnnualFinalBoard.DivisionKey("Primera"), null);
        final.Schedule(apertura.Id, clausura.Id, apertura.Id, clausura.Id, null, null, null, 2, 1, null, null);

        var visible = AnnualChampionSync.VisibleTitles(titles, new[] { final });

        Assert.Contains(visible, title => title.ChampionshipName == "Anual" && title.Year == 2026);
        Assert.Contains(visible, title => title.Year == 1998);

        var replacement = new Team(league, "Nuevo", "nuevo");
        titles[1] = new LeagueChampion(league, replacement, 2026, "Clausura", "Primera");
        var hidden = AnnualChampionSync.VisibleTitles(titles, new[] { final });

        Assert.DoesNotContain(hidden, title => title.ChampionshipName == "Anual" && title.Year == 2026);
        Assert.Contains(hidden, title => title.Year == 1998);
    }

    private sealed class AnnualSyncContext
    {
        public League League { get; }
        public Team Winner { get; }
        public LeagueChampion Apertura { get; }
        public LeagueChampion Clausura { get; }
        public LeagueChampion Annual { get; }
        public LeagueAnnualFinal Final { get; }
        public List<LeagueChampion> Champions { get; }
        public AnnualChampionSync Sync { get; }
        private readonly List<Team> _teams;

        private AnnualSyncContext(
            League league,
            Team winner,
            LeagueChampion apertura,
            LeagueChampion clausura,
            LeagueChampion annual,
            LeagueAnnualFinal final,
            List<LeagueChampion> champions,
            List<Team> teams,
            AnnualChampionSync sync)
        {
            League = league;
            Winner = winner;
            Apertura = apertura;
            Clausura = clausura;
            Annual = annual;
            Final = final;
            Champions = champions;
            _teams = teams;
            Sync = sync;
        }

        public Team AddTeam(string name)
        {
            var team = new Team(League, name, $"{name.ToLowerInvariant()}-{Guid.NewGuid():N}"[..24]);
            _teams.Add(team);
            return team;
        }

        public static AnnualSyncContext CreatePublishedFinal()
        {
            var league = new League("Liga Test", "AR", $"liga-{Guid.NewGuid():N}");
            league.SetHasAnnualFinal(true);
            var aperturaTeam = new Team(league, "Balak", "balak");
            var clausuraTeam = new Team(league, "Puesto Viejo", "puesto-viejo");
            var teams = new List<Team> { aperturaTeam, clausuraTeam };

            var apertura = new LeagueChampion(league, aperturaTeam, 2026, "Apertura", "Primera");
            var clausura = new LeagueChampion(league, clausuraTeam, 2026, "Clausura", "Primera");
            var annual = new LeagueChampion(league, aperturaTeam, 2026, "Anual", "Primera");
            annual.AddPhotos(new[] { "/uploads/anual.jpg" });
            var champions = new List<LeagueChampion> { apertura, clausura, annual };

            var final = new LeagueAnnualFinal(league, 2026, "Primera", AnnualFinalBoard.DivisionKey("Primera"), null);
            final.Schedule(aperturaTeam.Id, clausuraTeam.Id, aperturaTeam.Id, clausuraTeam.Id, new DateOnly(2026, 12, 20), null, null, 2, 0, null, null);

            var sync = new AnnualChampionSync(
                new MemoryChampionRepository(champions),
                new MemoryAnnualFinalRepository(final),
                new MemoryTeamRepository(teams));
            return new AnnualSyncContext(league, aperturaTeam, apertura, clausura, annual, final, champions, teams, sync);
        }
    }

    private sealed class MemoryChampionRepository : ILeagueChampionRepository
    {
        private readonly List<LeagueChampion> _items;

        public MemoryChampionRepository(List<LeagueChampion> items) => _items = items;

        public Task<LeagueChampion?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.SingleOrDefault(c => c.Id == id && c.DeletedAt == null));

        public Task<LeagueChampion?> FindByIdentityIncludingDeletedAsync(Guid leagueId, string identityKey, CancellationToken cancellationToken = default)
            => Task.FromResult(_items
                .Where(c => c.LeagueId == leagueId && c.IdentityKey == identityKey)
                .OrderBy(c => c.DeletedAt == null ? 0 : 1)
                .ThenByDescending(c => c.UpdatedAt)
                .FirstOrDefault());

        public Task<List<LeagueChampion>> ListAsync(Guid leagueId, LeagueChampionListFilter filter, CancellationToken cancellationToken = default)
        {
            IEnumerable<LeagueChampion> query = _items.Where(c => c.LeagueId == leagueId && c.DeletedAt == null);
            if (filter.Year.HasValue)
                query = query.Where(c => c.Year == filter.Year.Value);
            return Task.FromResult(query.ToList());
        }

        public Task<bool> ExistsActiveIdentityAsync(Guid leagueId, string identityKey, Guid? excludeId, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<bool> TeamHasActiveTitleAsync(Guid teamId, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<DivisionSeasonLink?> GetDivisionSeasonLinkAsync(Guid leagueId, Guid seasonId, Guid divisionId, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<bool> DivisionBelongsToLeagueAsync(Guid leagueId, Guid divisionId, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<LeagueChampionCatalog> GetCatalogAsync(Guid leagueId, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task AddAsync(LeagueChampion champion, CancellationToken cancellationToken = default)
        {
            _items.Add(champion);
            return Task.CompletedTask;
        }

        public Task UnlinkDivisionAsync(Guid divisionId, CancellationToken cancellationToken = default)
            => Task.CompletedTask;

        public void PreparePhotoSave(LeagueChampion champion, IEnumerable<LeagueChampionPhoto> newPhotos)
        {
        }
    }

    private sealed class MemoryAnnualFinalRepository : ILeagueAnnualFinalRepository
    {
        private readonly List<LeagueAnnualFinal> _items;

        public MemoryAnnualFinalRepository(LeagueAnnualFinal final) => _items = new List<LeagueAnnualFinal> { final };

        public Task<List<LeagueAnnualFinal>> ListAsync(Guid leagueId, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.Where(f => f.LeagueId == leagueId && f.DeletedAt == null).ToList());

        public Task<LeagueAnnualFinal?> FindAsync(Guid leagueId, int year, string divisionKey, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.SingleOrDefault(f =>
                f.LeagueId == leagueId && f.Year == year && f.DivisionKey == divisionKey && f.DeletedAt == null));

        public Task AddAsync(LeagueAnnualFinal final, CancellationToken cancellationToken = default)
        {
            _items.Add(final);
            return Task.CompletedTask;
        }
    }

    private sealed class MemoryTeamRepository : ITeamRepository
    {
        private readonly List<Team> _items;

        public MemoryTeamRepository(List<Team> items) => _items = items;

        public Task<Team?> GetByIdAsync(Guid id, CancellationToken cancellationToken = default)
            => Task.FromResult(_items.SingleOrDefault(t => t.Id == id));

        public Task<Team?> GetByLeagueIdAndSlugAsync(Guid leagueId, string slug, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<List<Team>> GetByLeagueIdAsync(Guid leagueId, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<List<Team>> GetNeverAssignedByLeagueIdAsync(Guid leagueId, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task<bool> HasAnySeasonAssignmentAsync(Guid teamId, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public Task AddAsync(Team team, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();

        public void Update(Team team) => throw new NotImplementedException();

        public Task RemoveAsync(Team team, CancellationToken cancellationToken = default)
            => throw new NotImplementedException();
    }
}
