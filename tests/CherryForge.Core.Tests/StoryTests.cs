using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;
using CherryForge.Core.Story;

namespace CherryForge.Core.Tests;

// The Protocol: the story file, gauntlets and the match rules story fights use.
public class StoryTests
{
    private static readonly StoryDefinition Story = StoryDefinition.Load(TestContent.PathTo("story", "story.json"));
    private static readonly Character Temper = Character.Load(TestContent.PathTo("fighters", "temper", "fighter.json"));
    private static readonly Character Enforcer = Character.Load(TestContent.PathTo("fighters", "cindrex-enforcer", "fighter.json"));

    [Fact]
    public void The_prologue_loads()
    {
        var prologue = Story.Chapters[0];
        Assert.Equal("PROLOGUE", prologue.Title);
        Assert.Equal("temper", prologue.Fighter);

        // scene, gauntlet, scene, fight, scene
        Assert.Collection(prologue.Steps,
            s => Assert.IsType<SceneStep>(s),
            s => Assert.Equal(3, Assert.IsType<FightStep>(s).Opponents.Count),
            s => Assert.IsType<SceneStep>(s),
            s => Assert.False(Assert.IsType<FightStep>(s).IsGauntlet),
            s => Assert.IsType<SceneStep>(s));
    }

    [Fact]
    public void Chapter_1_is_a_qualifier_then_Grind()
    {
        var chapter = Story.Chapters[1];
        Assert.Equal("chapter-1", chapter.Id);
        Assert.Equal("temper", chapter.Fighter);

        var fights = chapter.Steps.OfType<FightStep>().ToList();
        Assert.Equal(2, fights.Count);
        Assert.True(fights[0].IsGauntlet);
        Assert.Equal("grind", Assert.Single(fights[1].Opponents));
        Assert.Equal(2, fights[1].Rounds);
    }

    [Fact]
    public void Everything_the_story_uses_is_there()
    {
        foreach (var chapter in Story.Chapters)
        {
            Assert.True(Directory.Exists(TestContent.PathTo("fighters", chapter.Fighter)), $"no fighter \"{chapter.Fighter}\"");

            foreach (var scene in chapter.Steps.OfType<SceneStep>())
            {
                foreach (var panel in scene.Panels.Where(p => p.Image.Length > 0))
                    Assert.True(File.Exists(panel.Image), $"{panel.Image} is missing");
            }

            foreach (var fight in chapter.Steps.OfType<FightStep>())
            {
                Assert.True(File.Exists(TestContent.PathTo("arenas", fight.Arena, "arena.json")), $"no arena \"{fight.Arena}\"");
                foreach (var opponent in fight.Opponents)
                    Assert.True(Directory.Exists(TestContent.PathTo("fighters", opponent)), $"no fighter \"{opponent}\"");
            }
        }
    }

    [Fact]
    public void A_gauntlet_carries_your_health_and_tops_it_up()
    {
        var step = new FightStep("forge-floor", new[] { "a", "b", "c" }, 1, 150, 0.3f, "", 1);
        var run = new GauntletRun(step);

        Assert.Null(run.Rules.P1StartLife);
        Assert.True(run.Rules.PlayIntros);
        Assert.False(run.Rules.AllowMeltdown);

        Assert.False(run.Won(lifeLeft: 400, maxLife: 1000));
        Assert.Equal("b", run.Opponent);
        Assert.Equal(550, run.Rules.P1StartLife);
        Assert.False(run.Rules.PlayIntros);

        Assert.False(run.Won(lifeLeft: 900, maxLife: 1000));
        Assert.Equal(1000, run.Rules.P1StartLife); // never more than full

        Assert.True(run.Won(lifeLeft: 10, maxLife: 1000));
        Assert.True(run.IsFinished);

        run.Restart();
        Assert.Equal("a", run.Opponent);
        Assert.Null(run.Rules.P1StartLife);
    }

    [Fact]
    public void A_one_round_match_starts_with_the_carried_life_and_ends_after_one_round()
    {
        var rules = new MatchRules { RoundsToWin = 1, P1StartLife = 300, PlayIntros = false, AllowMeltdown = false };
        var match = new Match(new StageDefinition(), new Fighter(Temper, 1, 1), new Fighter(Enforcer, 2, 1), rules);

        Assert.Equal(300, match.P1.Life);
        Assert.Equal(MatchPhase.RoundCall, match.Phase);

        var cpu1 = new CpuController(31);
        var cpu2 = new CpuController(32);
        for (int i = 0; i < 60 * 120 && match.Phase != MatchPhase.MatchOver; i++)
            match.Tick(cpu1.NextInput(match.P1, match.P2), cpu2.NextInput(match.P2, match.P1));

        Assert.Equal(MatchPhase.MatchOver, match.Phase);
        Assert.Equal(1, match.RoundNumber);
    }

    [Fact]
    public void Story_only_fighters_stay_off_the_select_screen()
    {
        Assert.True(Enforcer.Profile.Npc);

        var roster = Roster.Arrange(TestContent.PathTo("roster.json"), new[] { Temper, Enforcer });
        Assert.DoesNotContain(roster, e => e.Character == Enforcer);
    }
}
