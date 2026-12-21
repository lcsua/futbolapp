using FootballManager.Application.UseCases.Leagues.AnnualFinals;

namespace FootballManager.Application.Tests;

public class AnnualFinalBoardTests
{
    private static readonly Guid Apertura = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Clausura = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public void Pairs_apertura_and_clausura_of_the_same_division_and_year()
    {
        var pairs = AnnualFinalBoard.Pair(new[]
        {
            Title(2026, "Apertura", "División A", Apertura, "Balak"),
            Title(2026, "Clausura", "División A", Clausura, "Puesto Viejo"),
            Title(2026, "Clausura", "División B", Clausura, "Puesto Viejo"),
        });

        var pair = Assert.Single(pairs);
        Assert.Equal("División A", pair.DivisionName);
        Assert.False(pair.SameChampion);
        Assert.Equal(Apertura, pair.Apertura.TeamId);
        Assert.Equal(Clausura, pair.Clausura.TeamId);
    }

    [Fact]
    public void Same_team_in_both_tournaments_is_the_annual_champion_without_a_match()
    {
        var pairs = AnnualFinalBoard.Pair(new[]
        {
            Title(2026, "Apertura 2026", "Senior", Apertura, "Expreso"),
            Title(2026, "Clausura", "Senior", Apertura, "Expreso"),
        });

        Assert.True(Assert.Single(pairs).SameChampion);
    }

    [Fact]
    public void Division_names_that_differ_only_by_accent_are_the_same_final()
    {
        var pairs = AnnualFinalBoard.Pair(new[]
        {
            Title(2026, "Apertura", "Division A", Apertura, "Balak"),
            Title(2026, "Clausura", "División A", Clausura, "Puesto Viejo"),
        });

        Assert.Single(pairs);
    }

    [Fact]
    public void Missing_one_tournament_does_not_create_a_final()
    {
        var pairs = AnnualFinalBoard.Pair(new[]
        {
            Title(2026, "Clausura", "Senior", Clausura, "Expreso"),
        });

        Assert.Empty(pairs);
    }

    private static AnnualTitleSource Title(int year, string championship, string division, Guid teamId, string teamName)
        => new(year, championship, division, null, new AnnualTitleSide(teamId, teamName, null));
}
