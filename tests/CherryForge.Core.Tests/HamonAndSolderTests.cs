using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Numerics;
using CherryForge.Core.Stages;
using static CherryForge.Core.Tests.TestFights;

namespace CherryForge.Core.Tests;

// Hamon (the blade) and Solder (traps and tricks).
public class HamonAndSolderTests
{
    private static Character Hamon => Load("hamon");
    private static Character Solder => Load("solder");
    private static Character Temper => Load("temper");

    private const InputButtons D = InputButtons.Down, L = InputButtons.Left, R = InputButtons.Right;
    private const InputButtons X = InputButtons.X, Y = InputButtons.Y, Z = InputButtons.Z, A = InputButtons.A;

    // ---- both of them ------------------------------------------------------------------------

    [Theory]
    [InlineData("hamon", "HAMON", "Sayo Mibu")]
    [InlineData("solder", "SOLDER", "Ilya Fen")]
    public void They_are_on_the_roster_and_playable(string id, string forgeName, string realName)
    {
        var fighter = Load(id);
        Assert.Equal(forgeName, fighter.Profile.ForgeName);
        Assert.Equal(realName, fighter.Profile.RealName);
        Assert.False(fighter.Profile.Npc);

        var roster = Roster.Arrange(TestContent.PathTo("roster.json"), new[] { Temper, fighter });
        var slot = Assert.Single(roster, e => e.Name == forgeName);
        Assert.False(slot.IsLocked);
        Assert.Equal(Fix.One / 4, new Fighter(fighter, 1, 1).Scale);
        foreach (var (name, number) in StandardNames.Animations)
            Assert.True(fighter.FindAnimation(number) != null, $"{id} has no \"{name}\" animation");
    }

    [Theory]
    [InlineData("hamon")]
    [InlineData("solder")]
    public void Every_hit_has_a_hitbox_and_the_meter_moves_cost_what_they_should(string id)
    {
        var fighter = Load(id);
        foreach (var state in fighter.States.Values)
        {
            var animation = fighter.FindAnimation(state.Anim ?? state.Number);
            Assert.NotNull(animation);
            foreach (var hit in state.HitDefs)
                Assert.True(animation!.Frames[hit.ActivationElement - 1].AttackBoxes.Count > 0, $"{id} {state.Name}: no hitbox");
        }

        Assert.Single(fighter.SpecialMoves, m => m.RequiredPower == 3000 && !m.IsEnhanced);
        Assert.Single(fighter.SpecialMoves, m => m.RequiredPower == 1000 && !m.IsEnhanced);
        Assert.Single(fighter.SpecialMoves, m => m.IsEnhanced);
        var meltdown = Assert.Single(fighter.SpecialMoves, m => m.IsMeltdown);
        Assert.NotNull(fighter.States[meltdown.StateNumber].Finish);
    }

    [Theory]
    [InlineData("hamon", InputButtons.Right, "edge-line")]
    [InlineData("hamon", InputButtons.Left, "mirror-guard")]
    [InlineData("hamon", InputButtons.Down, "crescent")]
    [InlineData("solder", InputButtons.Right, "tin-spit")]
    [InlineData("solder", InputButtons.Left, "tripwire")]
    [InlineData("solder", InputButtons.Down, "spark-mine")]
    public void Simple_inputs_give_each_direction_a_special(string id, InputButtons direction, string move)
    {
        var match = NewMatch(Load(id), Temper, -60, 60);
        match.P1.SimpleInputs = true;

        var result = Run(match, 30, p1: Inputs(direction, direction | InputButtons.Forge));

        Assert.Equal(move, result.P1Moves.FirstOrDefault());
    }

    [Fact]
    public void They_fight_the_same_way_every_time()
    {
        Match NewFight() => new(new StageDefinition(), new Fighter(Hamon, 1, 1), new Fighter(Solder, 2, 1));
        var first = NewFight();
        var second = NewFight();
        var cpu1 = CpuController.For(CpuLevel.Hard, 41);
        var cpu2 = CpuController.For(CpuLevel.Hard, 42);

        for (int tick = 0; tick < 2500; tick++)
        {
            var p1 = cpu1.NextInput(first.P1, first.P2);
            var p2 = cpu2.NextInput(first.P2, first.P1);
            first.Tick(p1, p2);
            second.Tick(p1, p2);
            Assert.True(first.Checksum() == second.Checksum(), $"the fights went different ways on tick {tick}");
        }

        Assert.True(first.P1.Life < first.P1.MaxLife || first.P2.Life < first.P2.MaxLife || first.RoundNumber > 1);
    }

    // ---- Hamon -------------------------------------------------------------------------------

    [Fact]
    public void Hamon_s_blade_out_reaches_temper_s_fists()
    {
        // the tip of her light punch is further out than his
        static float Reach(Character fighter)
        {
            var move = fighter.States[200];
            var frame = fighter.FindAnimation(move.Anim ?? 200)!.Frames[move.HitDefs[0].ActivationElement - 1];
            return frame.AttackBoxes.Max(b => b.Right);
        }
        Assert.True(Reach(Hamon) > Reach(Temper) * 1.2f);
    }

    [Fact]
    public void Wind_cut_flies_across_the_screen()
    {
        var match = NewMatch(Hamon, Temper, -100, 100);

        var result = Run(match, 120, p1: Inputs(D, R, R | Z));

        Assert.Contains("wind-cut", result.P1Moves);
        Assert.Contains(MatchEventKind.ProjectileFired, result.Events);
        Assert.True(match.P2.Life < match.P2.MaxLife, "the cut never got there");
    }

    [Fact]
    public void Mirror_guard_parries_a_jab_and_cuts_back()
    {
        // Hamon is P2, facing left - her back is to the right
        var match = NewMatch(Temper, Hamon, -20, 20);
        int jabAt = -1;

        var result = Run(match, 80,
            p1: i => i == jabAt ? X : InputButtons.None,
            p2: Inputs(D, R, R | Y),
            each: i =>
            {
                if (jabAt < 0 && match.P2.ActiveState?.Name == "mirror-guard")
                    jabAt = i + 2;
            });

        Assert.Contains("mirror-guard", result.P2Moves);
        Assert.Contains(MatchEventKind.Counter, result.Events);
        Assert.Equal(match.P2.MaxLife, match.P2.Life);
        Assert.True(match.P1.Life < match.P1.MaxLife, "the riposte should have hit him");
    }

    // ---- Solder ------------------------------------------------------------------------------

    private static readonly Func<int, InputButtons> PlantMine = Inputs(D, InputButtons.None, D, D | X);

    [Fact]
    public void Spark_mine_sits_on_the_floor_then_fizzles_out()
    {
        var match = NewMatch(Solder, Temper, -100, 100);

        var result = Run(match, 150, p1: PlantMine);

        Assert.Contains("spark-mine", result.P1Moves);
        var mine = Assert.Single(match.Projectiles);
        Assert.Equal(Fix.Zero, mine.VelX);

        Run(match, 300);
        Assert.Empty(match.Projectiles);
    }

    [Fact]
    public void Walking_onto_the_mine_trips_you()
    {
        var match = NewMatch(Solder, Temper, -60, 60);
        bool tripped = false;

        // Temper walks forward (left) once the mine is down
        Run(match, 120, p1: PlantMine, p2: i => i > 25 ? L : InputButtons.None,
            each: _ => tripped |= match.P2.State == FighterState.Fall);

        Assert.True(tripped, "he walked over it");
        Assert.True(match.P2.Life < match.P2.MaxLife);
    }

    [Fact]
    public void Tin_spit_only_flies_about_half_the_screen()
    {
        var match = NewMatch(Solder, Temper, -130, 130);

        var result = Run(match, 90, p1: Inputs(D, R, R | X));

        Assert.Contains("tin-spit", result.P1Moves);
        Assert.Contains(MatchEventKind.ProjectileFired, result.Events);
        Assert.Equal(match.P2.MaxLife, match.P2.Life);
        Assert.Empty(match.Projectiles);
    }

    [Fact]
    public void No_tin_spit_while_the_mine_is_down()
    {
        var match = NewMatch(Solder, Temper, -100, 100);
        Run(match, 40, p1: PlantMine);
        Assert.Single(match.Projectiles);

        var result = Run(match, 30, p1: Inputs(D, R, R | X));

        Assert.DoesNotContain("tin-spit", result.P1Moves);
    }

    [Fact]
    public void Tripwire_goes_under_a_standing_block()
    {
        var match = NewMatch(Solder, Temper, -30, 30);
        bool tripped = false;

        // Temper holds back (right) - a standing block
        var result = Run(match, 50, p1: Inputs(D, L, L | A), p2: _ => R,
            each: _ => tripped |= match.P2.State == FighterState.Fall);

        Assert.Equal("tripwire", result.P1Moves.FirstOrDefault());
        Assert.True(tripped, "it should have tripped him");
    }
}
