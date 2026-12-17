using FootballManager.Application.Standings;

namespace FootballManager.Application.Tests;

public class TitleLockTests
{
    private static readonly Guid Leader = Guid.Parse("aaaaaaaa-aaaa-aaaa-aaaa-aaaaaaaaaaaa");
    private static readonly Guid Chaser = Guid.Parse("bbbbbbbb-bbbb-bbbb-bbbb-bbbbbbbbbbbb");

    [Fact]
    public void Leader_is_secured_when_no_rival_can_reach_those_points()
    {
        var secured = TitleLock.SecuredIds(new[]
        {
            new TitleLockTeam(Leader, 1, 12, 0),
            new TitleLockTeam(Chaser, 2, 0, 1)
        });

        Assert.Contains(Leader, secured);
        Assert.Single(secured);
    }

    [Fact]
    public void A_possible_tie_keeps_the_first_place_open()
    {
        var secured = TitleLock.SecuredIds(new[]
        {
            new TitleLockTeam(Leader, 1, 6, 0),
            new TitleLockTeam(Chaser, 2, 3, 1)
        });

        Assert.Empty(secured);
    }

    [Fact]
    public void Finished_table_marks_the_official_first_place()
    {
        var secured = TitleLock.SecuredIds(new[]
        {
            new TitleLockTeam(Leader, 1, 10, 0),
            new TitleLockTeam(Chaser, 2, 10, 0)
        });

        Assert.Contains(Leader, secured);
        Assert.Single(secured);
    }

    [Fact]
    public void A_team_missing_from_the_table_can_still_catch_the_leader()
    {
        var absent = Guid.Parse("cccccccc-cccc-cccc-cccc-cccccccccccc");
        var table = new[] { new TitleLockTeam(Leader, 1, 6, 0) };
        var contenders = TitleLock.WithAbsentChallengers(
            table,
            new Dictionary<Guid, int> { [absent] = 2 });

        var secured = TitleLock.SecuredIds(contenders);

        Assert.Empty(secured);
        Assert.Contains(contenders, team => team.TeamId == absent && team.Points == 0 && team.Remaining == 2);
    }

    [Fact]
    public void A_single_team_is_not_marked()
    {
        var secured = TitleLock.SecuredIds(new[]
        {
            new TitleLockTeam(Leader, 1, 9, 0)
        });

        Assert.Empty(secured);
    }

    [Theory]
    [InlineData("SCHEDULED", false, true)]
    [InlineData("COMPLETED", true, false)]
    [InlineData("PLAYED", true, false)]
    [InlineData("CANCELLED", false, false)]
    [InlineData("SUSPENDED", false, true)]
    public void Pending_matches_follow_the_table_rules(string status, bool hasResult, bool pending)
    {
        Assert.Equal(pending, TitleLock.IsPending(status, hasResult));
    }
}
