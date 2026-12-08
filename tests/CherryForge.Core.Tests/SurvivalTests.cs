using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;
using CherryForge.Core.Survival;
using static CherryForge.Core.Tests.TestFights;

namespace CherryForge.Core.Tests;

// The Survival Circuit: content/survival/survival.json, the ladder it builds, scoring, and Crucible.
public class SurvivalTests
{
    private static readonly Lazy<SurvivalDefinition> Definition =
        new(() => SurvivalDefinition.Load(TestContent.PathTo("survival", "survival.json")));

    private static readonly string[] Launch = { "temper", "arc", "kiln", "hamon", "grind", "solder", "quench", "alloy", "flux", "anvil" };

    public static IEnumerable<object[]> LaunchFighters => Launch.Select(id => new object[] { id });

    // ---- the file ----------------------------------------------------------------------------

    [Fact]
    public void Every_launch_fighter_has_a_rival_and_an_ending()
    {
        var definition = Definition.Value;
        foreach (var id in Launch)
        {
            Assert.True(definition.Fighters.TryGetValue(id, out var fighter), $"{id} isn't in survival.json");
            Assert.Contains(fighter!.Rival, Launch);
            Assert.NotEqual(id, fighter.Rival);
            Assert.NotEmpty(fighter.RivalScene);
            Assert.NotEmpty(fighter.Ending);
            foreach (var panel in fighter.RivalScene.Concat(fighter.Ending))
            {
                Assert.False(string.IsNullOrWhiteSpace(panel.Text));
                Assert.True(panel.Image.Length == 0 || File.Exists(panel.Image), $"{id}: missing picture {panel.Image}");
            }
        }
    }

    [Fact]
    public void The_boss_is_crucible_with_a_scene_before_him()
    {
        var definition = Definition.Value;
        Assert.Equal("crucible", definition.Boss);
        Assert.NotEmpty(definition.BossScene);
        Assert.NotEmpty(definition.ShadowScene);
        Assert.All(definition.BossScene.Concat(definition.ShadowScene),
            panel => Assert.True(panel.Image.Length == 0 || File.Exists(panel.Image), panel.Image));
    }

    // ---- the ladder --------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(LaunchFighters))]
    public void The_ladder_is_five_fights_then_rival_shadow_and_crucible(string id)
    {
        var definition = Definition.Value;
        var run = SurvivalRun.Start(definition, id, Launch, seed: 1);
        var ladder = run.Ladder;

        Assert.Equal(8, ladder.Count);
        Assert.Equal(Enumerable.Range(1, 8), ladder.Select(s => s.Number));

        var randoms = ladder.Take(5).ToList();
        Assert.All(randoms, s => Assert.Equal(SurvivalStageKind.Fight, s.Kind));
        Assert.Equal(5, randoms.Select(s => s.Opponent).Distinct().Count());
        Assert.DoesNotContain(randoms, s => s.Opponent == id || s.Opponent == definition.Fighters[id].Rival);

        Assert.Equal(SurvivalStageKind.Rival, ladder[5].Kind);
        Assert.Equal(definition.Fighters[id].Rival, ladder[5].Opponent);
        Assert.Equal(2, ladder[5].Palette);

        Assert.Equal(SurvivalStageKind.Shadow, ladder[6].Kind);
        Assert.Equal(id, ladder[6].Opponent);
        Assert.Equal(2, ladder[6].Palette);

        Assert.Equal(SurvivalStageKind.Boss, ladder[7].Kind);
        Assert.Equal("crucible", ladder[7].Opponent);
    }

    [Theory]
    [MemberData(nameof(LaunchFighters))]
    public void Every_fight_is_somewhere_real_and_the_rival_is_on_home_ground(string id)
    {
        var definition = Definition.Value;
        var ladder = SurvivalRun.Start(definition, id, Launch, seed: 5).Ladder;

        foreach (var stage in ladder)
            Assert.True(File.Exists(TestContent.PathTo("arenas", stage.Arena, "arena.json")), $"stage {stage.Number}: no arena \"{stage.Arena}\"");

        Assert.Equal(definition.Fighters[id].RivalArena, ladder[5].Arena);
        Assert.Equal("slag-pits", ladder[6].Arena);
        Assert.Equal("forge-floor", ladder[7].Arena);
        Assert.True(ladder.Take(5).Select(s => s.Arena).Distinct().Count() >= 3, "the random fights should move around");
    }

    [Fact]
    public void The_cpu_gets_harder_as_you_climb()
    {
        var ladder = SurvivalRun.Start(Definition.Value, "temper", Launch, seed: 3).Ladder;
        for (int i = 1; i < ladder.Count; i++)
            Assert.True(ladder[i].BlockChance >= ladder[i - 1].BlockChance);
        Assert.True(ladder[^1].BlockChance > ladder[0].BlockChance);
    }

    [Fact]
    public void The_same_seed_gives_the_same_ladder_and_others_shuffle_it()
    {
        static string Order(int seed) =>
            string.Join(",", SurvivalRun.Start(Definition.Value, "arc", Launch, seed).Ladder.Select(s => s.Opponent));

        Assert.Equal(Order(42), Order(42));
        Assert.True(Enumerable.Range(0, 10).Select(Order).Distinct().Count() > 1, "every seed gave the same order");
    }

    // ---- scoring -----------------------------------------------------------------------------

    // Temper knocks out a Grind who has 1 life left, without being touched
    private static Match QuickWin()
    {
        var temper = Load("temper");
        var match = new Match(new StageDefinition { P1StartX = -20, P2StartX = 20 }, new Fighter(temper, 1, 1),
            new Fighter(Load("grind"), 2, 1), new MatchRules { PlayIntros = false, RoundsToWin = 1, AllowMeltdown = false });
        for (int i = 0; i < 600 && match.Phase != MatchPhase.Fighting; i++)
            match.Tick(FighterInput.None, FighterInput.None);
        match.P2.SetLife(1);
        for (int i = 0; i < 1200 && match.Phase != MatchPhase.MatchOver; i++)
            match.Tick(new FighterInput(i % 20 == 0 ? InputButtons.X : InputButtons.None), FighterInput.None);

        Assert.Equal(MatchPhase.MatchOver, match.Phase);
        Assert.Equal(match.P1, match.MatchWinner);
        return match;
    }

    [Fact]
    public void A_win_scores_the_stage_your_life_the_clock_and_a_perfect()
    {
        var run = SurvivalRun.Start(Definition.Value, "temper", Launch, seed: 1);
        var match = QuickWin();

        var lines = run.Won(match);

        Assert.Contains(lines, l => l.Label == "STAGE 1 CLEAR" && l.Points == SurvivalRun.StagePoints);
        Assert.Contains(lines, l => l.Label == "LIFE LEFT" && l.Points == match.P1.MaxLife * 2);
        Assert.Contains(lines, l => l.Label == "TIME LEFT" && l.Points > 0);
        Assert.Contains(lines, l => l.Label == "STRAIGHT ROUNDS");
        Assert.Contains(lines, l => l.Label == "PERFECT");
        Assert.Equal(lines.Sum(l => l.Points), run.Score);
        Assert.Equal(1, run.StageIndex);
    }

    [Fact]
    public void A_continue_costs_half_the_score()
    {
        var run = SurvivalRun.Start(Definition.Value, "temper", Launch, seed: 1);
        run.Won(QuickWin());
        int before = run.Score;

        run.Continue();

        Assert.Equal(before / 2, run.Score);
        Assert.Equal(1, run.Continues);
        Assert.Equal(1, run.StageIndex);
    }

    [Fact]
    public void Beating_crucible_finishes_the_climb_with_a_bonus_and_the_ending()
    {
        var run = SurvivalRun.Start(Definition.Value, "kiln", Launch, seed: 1);
        var match = QuickWin();
        IReadOnlyList<ScoreLine> last = Array.Empty<ScoreLine>();
        while (!run.IsFinished)
            last = run.Won(match);

        Assert.Equal(8, run.StagesCleared);
        Assert.Contains(last, l => l.Label == "CRUCIBLE DOWN" && l.Points == SurvivalRun.BossBonus);
        Assert.Contains(last, l => l.Label == "STAGE 8 CLEAR" && l.Points == 8 * SurvivalRun.StagePoints);
        Assert.NotEmpty(run.Ending);
        Assert.Contains("Kiln", run.Ending[0].Text);
    }

    [Fact]
    public void Every_fight_is_best_of_three_with_intros_and_meltdowns()
    {
        var rules = SurvivalRun.Start(Definition.Value, "temper", Launch, seed: 1).Rules;
        Assert.Equal(2, rules.RoundsToWin);
        Assert.True(rules.PlayIntros);
        Assert.True(rules.AllowMeltdown);
    }

    // ---- Crucible ----------------------------------------------------------------------------

    [Fact]
    public void Crucible_is_a_boss_only_fighter()
    {
        var crucible = Load("crucible");
        Assert.True(crucible.Profile.Npc);
        Assert.Equal("CRUCIBLE", crucible.Profile.ForgeName);

        var everyone = Launch.Select(Load).Append(crucible).ToList();
        Assert.DoesNotContain(Roster.Arrange(TestContent.PathTo("roster.json"), everyone), e => e.Character == crucible);
        Assert.Contains(Roster.Arrange(TestContent.PathTo("roster.json"), everyone, includeNpcs: true), e => e.Character == crucible);
    }

    [Fact]
    public void Crucible_is_tougher_than_anyone_on_the_roster()
    {
        int Life(string id) => new Fighter(Load(id), 1, 1).MaxLife;
        Assert.All(Launch, id => Assert.True(Life("crucible") > Life(id), $"{id} has as much life as the boss"));
    }

    [Fact]
    public void Crucible_s_heavy_attacks_are_armoured_and_his_grab_cant_be_broken()
    {
        var crucible = Load("crucible");
        Assert.NotNull(crucible.States[220].Armour);  // stand heavy punch
        Assert.NotNull(crucible.States[250].Armour);  // stand heavy kick
        var grip = crucible.States.Values.Single(s => s.Name == "crucible-grip");
        Assert.False(grip.Grab!.Escapable);
    }

    [Fact]
    public void A_crucible_fight_plays_the_same_way_every_time()
    {
        Match NewFight() => new(new StageDefinition(), new Fighter(Load("temper"), 1, 1), new Fighter(Load("crucible"), 2, 1));
        var first = NewFight();
        var second = NewFight();
        var cpu1 = CpuController.For(CpuLevel.Hard, 61);
        var cpu2 = CpuController.For(CpuLevel.Hard, 62);

        for (int tick = 0; tick < 2500; tick++)
        {
            var i1 = cpu1.NextInput(first.P1, first.P2);
            var i2 = cpu2.NextInput(first.P2, first.P1);
            first.Tick(i1, i2);
            second.Tick(i1, i2);
            Assert.True(first.Checksum() == second.Checksum(), $"the fights went different ways on tick {tick}");
        }
    }
}
