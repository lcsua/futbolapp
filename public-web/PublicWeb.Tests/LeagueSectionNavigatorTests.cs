using PublicWeb.Helpers;
using PublicWeb.Models.Public;

namespace PublicWeb.Tests;

public class LeagueSectionNavigatorTests
{
    [Theory]
    [InlineData(true, false, false, LeagueSeasonPhase.Upcoming, "fixture")]
    [InlineData(true, true, false, LeagueSeasonPhase.InProgress, "resumen")]
    [InlineData(false, true, false, LeagueSeasonPhase.Finished, "posiciones")]
    [InlineData(false, true, true, LeagueSeasonPhase.FinishedWithChampions, "campeones")]
    public void Phase_And_Default_Follow_Official_State(
        bool active,
        bool started,
        bool hasChampions,
        LeagueSeasonPhase expectedPhase,
        string expectedDefault)
    {
        var phase = LeagueSectionNavigator.ResolvePhase(active, started, hasChampions);
        Assert.Equal(expectedPhase, phase);
        Assert.Equal(expectedDefault, LeagueSectionNavigator.DefaultSectionKey(phase));
    }

    [Fact]
    public void FinishedWithChampions_Puts_Campeones_First()
    {
        var order = LeagueSectionNavigator.OrderFor(LeagueSeasonPhase.FinishedWithChampions);
        Assert.Equal("campeones", order[0]);
        Assert.Equal("resumen", order[1]);
        Assert.Equal("informacion", order[^1]);
    }

    [Fact]
    public void ActiveOrder_Keeps_Habitual_Sequence()
    {
        var order = LeagueSectionNavigator.OrderFor(LeagueSeasonPhase.InProgress);
        Assert.Equal(
            new[] { "resumen", "fixture", "posiciones", "predicciones", "resultados", "campeones", "informacion" },
            order);
    }

    [Fact]
    public void Resumen_Href_Keeps_Section_Queryable()
    {
        var href = LeagueSectionNavigator.BuildHref("liga", "resumen", "clausura-2026", null);
        Assert.Contains("section=resumen", href);
        Assert.Contains("season=clausura-2026", href);
    }

    [Fact]
    public void ResolveSeasonYear_Prefers_StartDate()
    {
        var season = new SeasonViewModel
        {
            Name = "Apertura 2025/26",
            StartDate = new DateOnly(2025, 8, 1),
            EndDate = new DateOnly(2026, 6, 30)
        };
        Assert.Equal(2025, LeagueSectionNavigator.ResolveSeasonYear(season));
        Assert.Equal(new[] { 2025, 2026 }, LeagueSectionNavigator.CandidateSeasonYears(season));
    }

    [Fact]
    public void EditionCopy_Does_Not_Duplicate_Year()
    {
        Assert.Equal("Clausura 2026", ChampionEditionCopy.Format("Clausura 2026", 2026));
        Assert.Equal("Apertura 2026", ChampionEditionCopy.Format("Apertura", 2026));
    }

    [Fact]
    public void SeasonHasRegisteredChampions_Matches_Linked_Or_Named_Title()
    {
        var season = new SeasonViewModel
        {
            Id = Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"),
            Name = "Clausura 2026",
            Slug = "clausura-2026",
            EndDate = new DateOnly(2026, 6, 30),
            IsActive = false
        };
        var page = new ChampionsPageViewModel
        {
            Groups =
            {
                new ChampionGroupViewModel
                {
                    Champions =
                    {
                        new ChampionCardViewModel
                        {
                            Year = 2026,
                            ChampionshipName = "Clausura",
                            ChampionshipSlug = "clausura",
                            SeasonId = season.Id
                        }
                    }
                }
            }
        };

        Assert.True(LeagueSectionNavigator.SeasonHasRegisteredChampions(season, page));
    }

    [Fact]
    public void PreferredChampionFilters_Use_Finished_Season_Not_Older_History()
    {
        var season = new SeasonViewModel
        {
            Id = Guid.NewGuid(),
            Name = "Clausura 2026",
            Slug = "clausura-2026",
            EndDate = new DateOnly(2026, 6, 30),
            IsActive = false
        };
        var page = new ChampionsPageViewModel
        {
            Groups =
            {
                new ChampionGroupViewModel
                {
                    Year = 2025,
                    ChampionshipName = "Apertura",
                    ChampionshipSlug = "apertura",
                    Champions =
                    {
                        new ChampionCardViewModel
                        {
                            Year = 2025,
                            ChampionshipName = "Apertura",
                            ChampionshipSlug = "apertura"
                        }
                    }
                },
                new ChampionGroupViewModel
                {
                    Year = 2026,
                    ChampionshipName = "Clausura",
                    ChampionshipSlug = "clausura",
                    Champions =
                    {
                        new ChampionCardViewModel
                        {
                            Year = 2026,
                            ChampionshipName = "Clausura",
                            ChampionshipSlug = "clausura",
                            SeasonId = season.Id
                        }
                    }
                }
            }
        };

        var preferred = LeagueSectionNavigator.PreferredChampionFilters(season, page);
        Assert.Equal(2026, preferred.Year);
        Assert.Equal("clausura", preferred.ChampionshipSlug);
    }
}
