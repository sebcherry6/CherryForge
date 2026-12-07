using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Numerics;
using CherryForge.Core.Stages;
using static CherryForge.Core.Tests.TestFights;

namespace CherryForge.Core.Tests;

// The last four launch fighters - Quench, Alloy, Flux and Anvil - and the full roster of ten.
public class LaunchRosterTests
{
    private static Character Temper => Load("temper");

    private const InputButtons D = InputButtons.Down, L = InputButtons.Left, R = InputButtons.Right;
    private const InputButtons X = InputButtons.X, Y = InputButtons.Y, Z = InputButtons.Z, A = InputButtons.A, B = InputButtons.B;

    [Fact]
    public void All_ten_launch_fighters_are_playable()
    {
        var ids = new[] { "temper", "arc", "kiln", "hamon", "grind", "solder", "quench", "alloy", "flux", "anvil" };
        var roster = Roster.Arrange(TestContent.PathTo("roster.json"), ids.Select(Load).ToList());

        Assert.Equal(10, roster.Count);
        Assert.DoesNotContain(roster, e => e.IsLocked);
        Assert.Equal(ids, roster.Select(e => e.Character!.Id));
    }

    [Theory]
    [InlineData("quench", "QUENCH", "Silvan Roth")]
    [InlineData("alloy", "ALLOY", "Maren Holt")]
    [InlineData("flux", "FLUX", "Subject 00")]
    [InlineData("anvil", "ANVIL", "Abel Dane")]
    public void They_are_set_up_like_everyone_else(string id, string forgeName, string realName)
    {
        var fighter = Load(id);
        Assert.Equal(forgeName, fighter.Profile.ForgeName);
        Assert.Equal(realName, fighter.Profile.RealName);
        Assert.False(fighter.Profile.Npc);
        Assert.False(string.IsNullOrWhiteSpace(fighter.Profile.Bio));
        Assert.Equal(Fix.One / 4, new Fighter(fighter, 1, 1).Scale);
        foreach (var (name, number) in StandardNames.Animations)
            Assert.True(fighter.FindAnimation(number) != null, $"{id} has no \"{name}\" animation");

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
        Assert.NotEmpty(fighter.Combos);
    }

    [Theory]
    [InlineData("quench", InputButtons.Right, "steam-kick")]
    [InlineData("quench", InputButtons.Left, "cold-snap")]
    [InlineData("quench", InputButtons.Down, "rising-heel")]
    [InlineData("alloy", InputButtons.Right, "double-leg")]
    [InlineData("alloy", InputButtons.Left, "leg-kick")]
    [InlineData("alloy", InputButtons.Down, "superman-punch")]
    [InlineData("flux", InputButtons.Right, "heart-shard")]
    [InlineData("flux", InputButtons.Left, "phase-back")]
    [InlineData("flux", InputButtons.Down, "overclock")]
    [InlineData("anvil", InputButtons.Right, "forge-press")]
    [InlineData("anvil", InputButtons.Left, "hammerlock")]
    [InlineData("anvil", InputButtons.Down, "shoulder-block")]
    public void Simple_inputs_give_each_direction_a_special(string id, InputButtons direction, string move)
    {
        var match = NewMatch(Load(id), Temper, -60, 60);
        match.P1.SimpleInputs = true;

        var result = Run(match, 30, p1: Inputs(direction, direction | InputButtons.Forge));

        Assert.Equal(move, result.P1Moves.FirstOrDefault());
    }

    [Theory]
    [InlineData("quench", "anvil")]
    [InlineData("alloy", "flux")]
    public void They_fight_the_same_way_every_time(string p1, string p2)
    {
        Match NewFight() => new(new StageDefinition(), new Fighter(Load(p1), 1, 1), new Fighter(Load(p2), 2, 1));
        var first = NewFight();
        var second = NewFight();
        var cpu1 = CpuController.For(CpuLevel.Hard, 51);
        var cpu2 = CpuController.For(CpuLevel.Hard, 52);

        for (int tick = 0; tick < 2500; tick++)
        {
            var i1 = cpu1.NextInput(first.P1, first.P2);
            var i2 = cpu2.NextInput(first.P2, first.P1);
            first.Tick(i1, i2);
            second.Tick(i1, i2);
            Assert.True(first.Checksum() == second.Checksum(), $"the fights went different ways on tick {tick}");
        }

        Assert.True(first.P1.Life < first.P1.MaxLife || first.P2.Life < first.P2.MaxLife || first.RoundNumber > 1);
    }

    // ---- Quench ------------------------------------------------------------------------------

    [Fact]
    public void Cold_snap_counters_a_jab_with_a_spinning_kick()
    {
        // Quench is P2, facing left - his back is to the right
        var match = NewMatch(Temper, Load("quench"), -20, 20);
        int jabAt = -1;

        var result = Run(match, 80,
            p1: i => i == jabAt ? X : InputButtons.None,
            p2: Inputs(D, R, R | B),
            each: i =>
            {
                if (jabAt < 0 && match.P2.ActiveState?.Name == "cold-snap")
                    jabAt = i + 2;
            });

        Assert.Contains(MatchEventKind.Counter, result.Events);
        Assert.Contains("cold-snap-kick", result.P2Moves);
        Assert.Equal(match.P2.MaxLife, match.P2.Life);
        Assert.True(match.P1.Life < match.P1.MaxLife, "the spinning kick should have hit him");
    }

    // ---- Alloy -------------------------------------------------------------------------------

    [Fact]
    public void Superman_punch_leaves_the_ground_and_blocks_standing_only()
    {
        var alloy = Load("alloy");
        var hit = Assert.Single(alloy.States.Values.Single(s => s.Name == "superman-punch").HitDefs);
        Assert.True(hit.CanBeGuarded('H'));
        Assert.False(hit.CanBeGuarded('L'));

        var match = NewMatch(alloy, Temper, -100, 100);
        bool airborne = false;
        var result = Run(match, 60, p1: Inputs(D, InputButtons.None, D, D | Z), each: _ => airborne |= match.P1.IsAirborne);

        Assert.Contains("superman-punch", result.P1Moves);
        Assert.True(airborne, "she should hop into the punch");
        Assert.False(match.P1.IsAirborne);
    }

    [Fact]
    public void The_double_leg_can_be_broken_like_a_throw()
    {
        var match = NewMatch(Load("alloy"), Temper, -20, 20);

        var result = Run(match, 60, p1: Inputs(D, R, R | A),
            p2: i => match.P2.State == FighterState.Thrown && i % 2 == 0 ? X | A : InputButtons.None);

        Assert.Contains("double-leg", result.P1Moves);
        Assert.Contains(MatchEventKind.Grab, result.Events);
        Assert.Contains(MatchEventKind.ThrowEscape, result.Events);
    }

    // ---- Flux --------------------------------------------------------------------------------

    [Fact]
    public void Phase_step_teleports_and_cant_be_hit_while_gone()
    {
        var flux = Load("flux");
        var phase = flux.States.Values.Single(s => s.Name == "phase-step");
        Assert.Empty(flux.FindAnimation(phase.Anim!.Value)!.Frames[1].HurtBoxes);

        var match = NewMatch(flux, Temper, -150, 150);
        var start = match.P1.X;
        Fix biggestJump = Fix.Zero;
        var last = start;

        Run(match, 40, p1: Inputs(D, R, R | A), each: _ =>
        {
            biggestJump = Fix.Max(biggestJump, match.P1.X - last);
            last = match.P1.X;
        });

        // one tick moves them further than anyone can run
        Assert.True(biggestJump > (Fix)40, $"jumped {biggestJump} in one tick");
    }

    [Fact]
    public void Heart_shard_flies_and_hits()
    {
        var match = NewMatch(Load("flux"), Temper, -100, 100);

        var result = Run(match, 120, p1: Inputs(D, R, R | X));

        Assert.Contains("heart-shard", result.P1Moves);
        Assert.True(match.P2.Life < match.P2.MaxLife, "the shard never got there");
    }

    // ---- Anvil -------------------------------------------------------------------------------

    [Fact]
    public void Hammerlock_throws_them_behind_him_and_cant_be_broken()
    {
        var match = NewMatch(Load("anvil"), Temper, -20, 20);
        bool held = false;

        // down, back + light kick; Temper mashes the escape the whole time
        var result = Run(match, 120, p1: Inputs(D, L, L | A),
            p2: i => match.P2.State == FighterState.Thrown && i % 2 == 0 ? X | A : InputButtons.None,
            each: _ => held |= match.P2.State == FighterState.Thrown);

        Assert.Contains("hammerlock", result.P1Moves);
        Assert.True(held, "the grab never caught him");
        Assert.DoesNotContain(MatchEventKind.ThrowEscape, result.Events);
        Assert.True(match.P2.X < match.P1.X, "he should have landed on the other side");
    }

    [Fact]
    public void Forge_press_hurts_more_than_any_throw()
    {
        var match = NewMatch(Load("anvil"), Temper, -20, 20);

        var result = Run(match, 120, p1: Inputs(D, R, R | Z),
            p2: i => match.P2.State == FighterState.Thrown && i % 2 == 0 ? X | A : InputButtons.None);

        Assert.Contains("forge-press", result.P1Moves);
        Assert.DoesNotContain(MatchEventKind.ThrowEscape, result.Events);
        Assert.True(match.P2.MaxLife - match.P2.Life >= 170);
    }

    [Fact]
    public void Anvil_s_heartfire_is_a_grab()
    {
        var weld = Load("anvil").States.Values.Single(s => s.Name == "final-weld");
        Assert.NotNull(weld.Grab);
        Assert.False(weld.Grab!.Escapable);
        Assert.True(weld.SuperPause > 0);
    }
}
