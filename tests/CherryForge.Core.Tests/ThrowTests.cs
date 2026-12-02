using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// Throws: light punch + light kick close up, escaped with light punch + light kick in time.
public class ThrowTests
{
    private static readonly Character Temper = Character.Load(TestContent.PathTo("fighters", "temper", "fighter.json"));

    private static Match NewMatch(float p1X = -20, float p2X = 20) =>
        new(new StageDefinition { P1StartX = p1X, P2StartX = p2X }, new Fighter(Temper, 1, 1), new Fighter(Temper, 2, 2),
            new MatchRules { PlayIntros = false });

    private static void TickUntilFighting(Match match)
    {
        for (int i = 0; i < 600 && match.Phase != MatchPhase.Fighting; i++)
            match.Tick(FighterInput.None, FighterInput.None);
        Assert.Equal(MatchPhase.Fighting, match.Phase);
    }

    // runs the match for a while; p1/p2 say what each side holds on each tick (missing = nothing)
    private static List<MatchEventKind> Run(Match match, int ticks,
        Func<int, InputButtons>? p1 = null, Func<int, InputButtons>? p2 = null, Action<int>? each = null)
    {
        var events = new List<MatchEventKind>();
        for (int i = 0; i < ticks; i++)
        {
            match.Tick(new FighterInput(p1?.Invoke(i) ?? InputButtons.None), new FighterInput(p2?.Invoke(i) ?? InputButtons.None));
            events.AddRange(match.Events.Select(e => e.Kind));
            each?.Invoke(i);
        }
        return events;
    }

    private static InputButtons Throw(int tick) => tick == 0 ? InputButtons.X | InputButtons.A : InputButtons.None;

    [Fact]
    public void Light_punch_and_light_kick_up_close_throws()
    {
        var match = NewMatch();
        TickUntilFighting(match);

        bool held = false;
        var events = Run(match, 90, p1: Throw, each: _ => held |= match.P2.State == FighterState.Thrown);

        Assert.True(held, "they were never caught");
        Assert.Contains(MatchEventKind.Grab, events);
        Assert.Contains(MatchEventKind.HeavyHit, events);
        Assert.True(match.P2.Life < match.P2.MaxLife);
        Assert.Null(match.Thrower);
    }

    [Fact]
    public void Light_punch_a_tick_early_still_throws()
    {
        var match = NewMatch();
        TickUntilFighting(match);

        var events = Run(match, 90, p1: t => t switch { 0 => InputButtons.X, 1 => InputButtons.X | InputButtons.A, _ => InputButtons.None });

        Assert.Contains(MatchEventKind.Grab, events);
    }

    [Fact]
    public void Pressing_it_back_in_time_escapes()
    {
        var match = NewMatch();
        TickUntilFighting(match);

        int caughtAt = -1;
        var events = Run(match, 90, p1: Throw,
            p2: t => caughtAt >= 0 && t == caughtAt + 4 ? InputButtons.X | InputButtons.A : InputButtons.None,
            each: t => { if (caughtAt < 0 && match.P2.State == FighterState.Thrown) caughtAt = t; });

        Assert.Contains(MatchEventKind.Grab, events);
        Assert.Contains(MatchEventKind.ThrowEscape, events);
        Assert.DoesNotContain(MatchEventKind.HeavyHit, events);
        Assert.Equal(match.P2.MaxLife, match.P2.Life);
    }

    [Fact]
    public void Too_late_and_youre_thrown_anyway()
    {
        var match = NewMatch();
        TickUntilFighting(match);

        int caughtAt = -1;
        var events = Run(match, 90, p1: Throw,
            p2: t => caughtAt >= 0 && t == caughtAt + Match.EscapeWindow + 3 ? InputButtons.X | InputButtons.A : InputButtons.None,
            each: t => { if (caughtAt < 0 && match.P2.State == FighterState.Thrown) caughtAt = t; });

        Assert.DoesNotContain(MatchEventKind.ThrowEscape, events);
        Assert.True(match.P2.Life < match.P2.MaxLife);
    }

    [Fact]
    public void Out_of_reach_it_whiffs()
    {
        var match = NewMatch(-120, 120);
        TickUntilFighting(match);

        var events = Run(match, 90, p1: Throw);

        Assert.DoesNotContain(MatchEventKind.Grab, events);
        Assert.Equal(match.P2.MaxLife, match.P2.Life);
        Assert.Equal(FighterState.Stand, match.P1.State);
    }

    [Fact]
    public void You_cant_throw_someone_in_the_air()
    {
        var match = NewMatch();
        TickUntilFighting(match);

        // P2 jumps straight up; P1 goes for the throw once they're off the ground
        int throwAt = -1;
        var events = Run(match, 90,
            p1: t => t == throwAt ? InputButtons.X | InputButtons.A : InputButtons.None,
            p2: t => t < 3 ? InputButtons.Up : InputButtons.None,
            each: t => { if (throwAt < 0 && match.P2.IsAirborne) throwAt = t + 1; });

        Assert.True(throwAt > 0, "P2 never left the ground");
        Assert.DoesNotContain(MatchEventKind.Grab, events);
    }

    [Fact]
    public void A_back_throw_lands_them_on_the_other_side()
    {
        var match = NewMatch();
        TickUntilFighting(match);
        Assert.True(match.P2.X > match.P1.X);

        // P1 faces right, so back is left
        Run(match, 90, p1: t => t == 0 ? InputButtons.Left | InputButtons.X | InputButtons.A : InputButtons.None);

        Assert.True(match.P2.Life < match.P2.MaxLife);
        Assert.True(match.P2.X < match.P1.X, "they should have been thrown behind");
    }

    [Fact]
    public void The_block_dummy_breaks_every_throw()
    {
        var match = NewMatch();
        TickUntilFighting(match);
        var dummy = new DummyController { Mode = DummyMode.Block };

        var events = new List<MatchEventKind>();
        for (int i = 0; i < 90; i++)
        {
            match.Tick(new FighterInput(Throw(i)), dummy.NextInput(match.P2, match.P1));
            events.AddRange(match.Events.Select(e => e.Kind));
        }

        Assert.Contains(MatchEventKind.ThrowEscape, events);
        Assert.Equal(match.P2.MaxLife, match.P2.Life);
    }

    [Fact]
    public void Rollback_in_the_middle_of_a_throw_replays_the_same()
    {
        var match = NewMatch();
        TickUntilFighting(match);

        // into the hold
        Run(match, 6, p1: Throw);
        Assert.NotNull(match.Thrower);

        var saved = match.Save();
        Run(match, 60);
        uint after = match.Checksum();
        int life = match.P2.Life;

        match.Restore(saved);
        Assert.NotNull(match.Thrower);
        Run(match, 60);
        Assert.Equal(after, match.Checksum());
        Assert.Equal(life, match.P2.Life);
    }

    [Fact]
    public void Every_greybox_fighter_can_throw_and_be_thrown()
    {
        foreach (var id in new[] { "temper", "grind", "cindrex-enforcer" })
        {
            var fighter = Character.Load(TestContent.PathTo("fighters", id, "fighter.json"));
            Assert.NotNull(fighter.States[800].Grab);
            Assert.True(fighter.States[810].Grab!.Behind);
            Assert.NotNull(fighter.FindAnimation(5320));
        }
    }
}
