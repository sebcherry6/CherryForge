using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// The rest of the combat core: enhanced (EX) specials, simple inputs, the input buffer and the
// CPU's difficulty levels.
public class CombatCoreTests
{
    private static Character Temper => TestContent.Temper.Value;
    private static Character Grind => TestContent.Grind.Value;

    private static Match NewMatch(float p1X = -20, float p2X = 20, bool fullMeters = false, Character? p1 = null)
    {
        // the Combat Lab's rules keep the meters full on request and skip the intros
        var rules = fullMeters ? MatchRules.CombatLab : new MatchRules { PlayIntros = false };
        var match = new Match(new StageDefinition { P1StartX = p1X, P2StartX = p2X },
            new Fighter(p1 ?? Temper, 1, 1), new Fighter(Temper, 2, 2), rules) { FullMeters = fullMeters };
        for (int i = 0; i < 600 && match.Phase != MatchPhase.Fighting; i++)
            match.Tick(FighterInput.None, FighterInput.None);
        Assert.Equal(MatchPhase.Fighting, match.Phase);
        return match;
    }

    // runs P1's inputs one per tick (then nothing), and returns the names of the moves P1 started
    private static List<string> Run(Match match, InputButtons[] p1, int ticks = 60)
    {
        var started = new List<string>();
        string? last = null;
        int lastTime = -1;
        for (int i = 0; i < ticks; i++)
        {
            match.Tick(new FighterInput(i < p1.Length ? p1[i] : InputButtons.None), FighterInput.None);
            var name = match.P1.State == FighterState.Attack ? match.P1.ActiveState?.Name : null;

            // a move starting: its clock is at 0, and it's a different move or the last one had moved on
            if (name != null && match.P1.StateTime == 0 && (name != last || lastTime != 0))
                started.Add(name);
            last = name;
            lastTime = match.P1.StateTime;
        }
        return started;
    }

    private static readonly InputButtons R = InputButtons.Right, D = InputButtons.Down;

    // ---- enhanced specials -------------------------------------------------------------------

    [Fact]
    public void Two_punches_with_a_bar_does_the_enhanced_version()
    {
        var match = NewMatch(fullMeters: true);
        var started = Run(match, new[] { D, D | R, R, R | InputButtons.X | InputButtons.Y });

        Assert.Equal("breaker-ex", started.FirstOrDefault());
    }

    [Fact]
    public void The_second_punch_a_tick_late_still_counts()
    {
        var match = NewMatch(fullMeters: true);
        var started = Run(match, new[] { D, D | R, R, R | InputButtons.X, R | InputButtons.X | InputButtons.Y });

        // Breaker starts on the first punch and turns into Breaker EX on the second
        Assert.Equal("breaker-ex", started.Last());
    }

    [Fact]
    public void Without_the_meter_two_punches_is_just_the_normal_special()
    {
        var match = NewMatch();
        match.P1.SetPower(0);

        var started = Run(match, new[] { D, D | R, R, R | InputButtons.X | InputButtons.Y });

        Assert.Equal("breaker", started.FirstOrDefault());
        Assert.DoesNotContain("breaker-ex", started);
    }

    [Fact]
    public void The_enhanced_version_costs_a_bar_and_hits_harder()
    {
        var match = NewMatch();
        match.P1.SetPower(1000);

        Run(match, new[] { D, D | R, R, R | InputButtons.X | InputButtons.Y }, ticks: 90);

        Assert.True(match.P1.Power < 1000, "it should have spent the bar");
        Assert.Equal(1000 - 125, match.P2.Life);
    }

    [Fact]
    public void Every_enhanced_special_has_a_plain_version_and_costs_a_bar()
    {
        foreach (var fighter in new[] { Temper, Grind, TestContent.Arc.Value, TestContent.Kiln.Value })
        {
            var enhanced = fighter.SpecialMoves.Where(m => m.IsEnhanced).ToList();
            Assert.NotEmpty(enhanced);
            foreach (var move in enhanced)
            {
                Assert.Equal(1000, move.RequiredPower);
                Assert.Contains(fighter.SpecialMoves, m => !m.IsEnhanced && m.CommandName + " EX" == move.CommandName);
            }
        }
    }

    // ---- simple inputs -----------------------------------------------------------------------

    [Theory]
    [InlineData(InputButtons.Right, "breaker")]   // forward
    [InlineData(InputButtons.Left, "redline")]    // back
    [InlineData(InputButtons.Down, "overdrive")]  // down
    public void Simple_inputs_do_specials_with_forge_and_a_direction(InputButtons direction, string move)
    {
        var match = NewMatch();
        match.P1.SimpleInputs = true;

        var started = Run(match, new[] { direction, direction | InputButtons.Forge });

        Assert.Equal(move, started.FirstOrDefault());
    }

    [Fact]
    public void Without_simple_inputs_forge_and_a_direction_does_nothing_special()
    {
        // no ki either, or Forge on its own would fire the Forge Art
        var match = NewMatch();
        match.P1.SetPower(0);

        var started = Run(match, new[] { R, R | InputButtons.Forge });

        Assert.Empty(started);
    }

    [Fact]
    public void Simple_inputs_leave_forge_on_its_own_for_the_meter_moves()
    {
        var match = NewMatch(fullMeters: true);
        match.P1.SimpleInputs = true;

        var started = Run(match, new[] { InputButtons.None, InputButtons.Forge });

        Assert.Equal("protocol-breach", started.FirstOrDefault());
    }

    // ---- the input buffer --------------------------------------------------------------------

    [Fact]
    public void A_button_pressed_just_before_recovering_still_comes_out()
    {
        // far apart so the jab misses (no hit pause to muddy the timing)
        var match = NewMatch(-120, 120);
        var jab = Enumerable.Range(0, 30).Select(_ => InputButtons.None).ToArray();
        jab[0] = InputButtons.X;

        // press again a couple of ticks before the jab ends
        int length = Temper.FindAnimation(Temper.States[200].Anim ?? 200)!.Frames.Sum(f => f.Time);
        jab[length - 2] = InputButtons.X;

        var started = Run(match, jab);

        Assert.Equal(new[] { "stand-x", "stand-x" }, started);
    }

    [Fact]
    public void A_button_pressed_too_early_is_forgotten()
    {
        var match = NewMatch(-120, 120);
        var jab = Enumerable.Range(0, 40).Select(_ => InputButtons.None).ToArray();
        jab[0] = InputButtons.X;
        jab[2] = InputButtons.X; // way before the jab ends

        var started = Run(match, jab);

        Assert.Single(started);
    }

    // ---- CPU difficulty ----------------------------------------------------------------------

    private static (int Guards, int Hits) Defend(CpuLevel level)
    {
        int guards = 0, hits = 0;
        foreach (int seed in new[] { 71, 73, 75 })
        {
            // a Normal CPU attacks, the CPU being tested defends
            var match = new Match(new StageDefinition(), new Fighter(Temper, 1, 1), new Fighter(Grind, 2, 1),
                new MatchRules { PlayIntros = false, RoundsToWin = 9 });
            var attacker = new CpuController(seed) { BlockChance = 0 };
            var defender = CpuController.For(level, seed + 1);

            // Only attacks that arrive while the defender is free to block count - a CPU that's in the
            // middle of its own move can't block, and that's about how aggressive it is, not how well it
            // defends. Match events don't say who got hit, so watch the defender's own state.
            var before = match.P2.State;
            for (int i = 0; i < 60 * 120; i++)
            {
                match.Tick(attacker.NextInput(match.P1, match.P2), defender.NextInput(match.P2, match.P1));
                var now = match.P2.State;
                bool couldBlock = before is FighterState.Stand or FighterState.Walk or FighterState.Crouch or FighterState.Guard;
                if (now != before && couldBlock)
                {
                    if (now == FighterState.GuardHit) guards++;
                    else if (now is FighterState.HitStun or FighterState.Fall) hits++;
                }
                before = now;
            }
        }
        return (guards, hits);
    }

    [Fact]
    public void Hard_blocks_more_than_easy()
    {
        var easy = Defend(CpuLevel.Easy);
        var hard = Defend(CpuLevel.Hard);

        double Rate((int Guards, int Hits) r) => r.Guards / (double)Math.Max(1, r.Guards + r.Hits);
        Assert.True(Rate(hard) > Rate(easy) + 0.2,
            $"hard blocked {Rate(hard):P0} ({hard.Guards}/{hard.Guards + hard.Hits}), easy {Rate(easy):P0} ({easy.Guards}/{easy.Guards + easy.Hits})");
    }

    [Fact]
    public void Hard_combos_its_normals_into_specials()
    {
        // a Hard Temper against a Temper standing still
        var match = NewMatch(-40, 40);
        var cpu = CpuController.For(CpuLevel.Hard, 81);

        int combos = 0;
        for (int i = 0; i < 60 * 30; i++)
        {
            bool stunned = match.P2.State is FighterState.HitStun;
            match.Tick(cpu.NextInput(match.P1, match.P2), FighterInput.None);
            if (stunned && match.P1.ActiveState?.Name == "breaker" && match.P1.StateTime == 0)
                combos++;
        }

        Assert.True(combos > 0, "it never cancelled a normal into Breaker");
    }

    [Fact]
    public void Normal_is_the_cpu_it_always_was()
    {
        // the default controller and the Normal level make exactly the same fight
        Match Fight(CpuController p2)
        {
            var match = new Match(new StageDefinition(), new Fighter(Temper, 1, 1), new Fighter(Grind, 2, 1));
            var p1 = new CpuController(91);
            for (int i = 0; i < 1500; i++)
                match.Tick(p1.NextInput(match.P1, match.P2), p2.NextInput(match.P2, match.P1));
            return match;
        }

        Assert.Equal(Fight(new CpuController(92)).Checksum(), Fight(CpuController.For(CpuLevel.Normal, 92)).Checksum());
    }
}
