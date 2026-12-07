using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// The Combat Lab: training rules, the dummy and the frame data tracker.
public class CombatLabTests
{
    private static readonly Character Temper = Character.Load(TestContent.PathTo("fighters", "temper", "fighter.json"));

    // close enough that Temper's jab reaches without walking
    private static readonly StageDefinition CloseStart = new() { P1StartX = -20, P2StartX = 20 };

    private static Match NewLab() =>
        new(CloseStart, new Fighter(Temper, 1, 1), new Fighter(Temper, 2, 2), MatchRules.CombatLab);

    // ticks through ROUND 1 / FIGHT until both fighters can move
    private static void StartFighting(Match match, DummyController dummy, FrameDataTracker? frames = null)
    {
        for (int i = 0; i < 600 && match.Phase != MatchPhase.Fighting; i++)
            Tick(match, InputButtons.None, dummy, frames);
        Assert.Equal(MatchPhase.Fighting, match.Phase);
    }

    private static void Tick(Match match, InputButtons p1, DummyController dummy, FrameDataTracker? frames = null)
    {
        match.Tick(new FighterInput(p1), dummy.NextInput(match.P2, match.P1));
        frames?.Observe(match);
    }

    // presses a button for one tick, then lets go and waits
    private static List<MatchEventKind> Press(Match match, InputButtons button, DummyController dummy, FrameDataTracker? frames = null, int wait = 90)
    {
        var events = new List<MatchEventKind>();
        for (int i = 0; i < wait; i++)
        {
            Tick(match, i == 0 ? button : InputButtons.None, dummy, frames);
            events.AddRange(match.Events.Select(e => e.Kind));
        }
        return events;
    }

    [Fact]
    public void Nobody_can_lose_in_the_Combat_Lab()
    {
        var match = NewLab();
        var p1 = new CpuController(seed: 41) { BlockChance = 0 };
        var dummy = new DummyController { Mode = DummyMode.Fight };

        // two CPUs going at it for two minutes - far longer than a round's clock
        for (int i = 0; i < 60 * 120; i++)
            match.Tick(p1.NextInput(match.P1, match.P2), dummy.NextInput(match.P2, match.P1));

        Assert.Equal(MatchPhase.Fighting, match.Phase);
        Assert.Equal(1, match.RoundNumber);
    }

    [Fact]
    public void Health_refills_once_things_calm_down()
    {
        var match = NewLab();
        var dummy = new DummyController();
        StartFighting(match, dummy);

        // one tick after the jab lands, the dummy is hurt
        bool hurt = false;
        for (int i = 0; i < 40 && !hurt; i++)
        {
            Tick(match, i == 0 ? InputButtons.X : InputButtons.None, dummy);
            hurt = match.P2.Life < match.P2.MaxLife;
        }
        Assert.True(hurt, "the jab never landed");

        for (int i = 0; i < 150; i++)
            Tick(match, InputButtons.None, dummy);
        Assert.Equal(match.P2.MaxLife, match.P2.Life);
    }

    [Fact]
    public void Full_meter_stays_full()
    {
        var match = NewLab();
        match.FullMeters = true;
        var dummy = new DummyController();
        StartFighting(match, dummy);

        Assert.Equal(match.P1.MaxPower, match.P1.Power);

        // spend it on the Heartfire, and it's back once the super pause is over
        Press(match, InputButtons.Forge, dummy, wait: 150);
        Assert.Equal(match.P1.MaxPower, match.P1.Power);
    }

    [Fact]
    public void The_jab_gets_its_frame_data()
    {
        var match = NewLab();
        var dummy = new DummyController();
        var frames = new FrameDataTracker();
        StartFighting(match, dummy, frames);

        var events = Press(match, InputButtons.X, dummy, frames);
        Assert.Contains(MatchEventKind.Hit, events);

        // the jab: a short wind-up, the punch out for 4 ticks, then pulling it back
        var jab = Assert.IsType<FrameData>(frames.Last);
        Assert.Equal(200, jab.Move);
        Assert.InRange(jab.Startup, 2, 3);
        Assert.InRange(jab.Active, 3, 5);
        Assert.InRange(jab.Recovery, 4, 10);
        Assert.False(jab.Blocked);
        Assert.False(jab.KnockedDown);
        Assert.NotNull(jab.Advantage);

        Assert.Equal(1, frames.LastComboHits);
        Assert.True(frames.LastComboDamage > 0);
    }

    [Fact]
    public void The_numbers_are_the_same_whether_it_hits_or_whiffs()
    {
        // hit pause stops the attacker's clock, so it mustn't stretch the active frames
        var near = NewLab();
        var nearDummy = new DummyController();
        var nearFrames = new FrameDataTracker();
        StartFighting(near, nearDummy, nearFrames);
        Press(near, InputButtons.X, nearDummy, nearFrames);

        var far = new Match(new StageDefinition { P1StartX = -120, P2StartX = 120 },
            new Fighter(Temper, 1, 1), new Fighter(Temper, 2, 2), MatchRules.CombatLab);
        var farDummy = new DummyController();
        var farFrames = new FrameDataTracker();
        StartFighting(far, farDummy, farFrames);
        Press(far, InputButtons.X, farDummy, farFrames);

        var hit = Assert.IsType<FrameData>(nearFrames.Last);
        var whiff = Assert.IsType<FrameData>(farFrames.Last);
        Assert.Equal((whiff.Startup, whiff.Active, whiff.Recovery), (hit.Startup, hit.Active, hit.Recovery));
        Assert.Null(whiff.Advantage);
    }

    [Fact]
    public void The_block_dummy_blocks_high_and_low()
    {
        var match = NewLab();
        var dummy = new DummyController { Mode = DummyMode.Block };
        var frames = new FrameDataTracker();
        StartFighting(match, dummy, frames);

        // the jab is blocked standing...
        var events = Press(match, InputButtons.X, dummy, frames);
        Assert.Contains(MatchEventKind.Guard, events);
        Assert.DoesNotContain(MatchEventKind.Hit, events);
        Assert.True(Assert.IsType<FrameData>(frames.Last).Blocked);

        // ...and the sweep crouching, because it can't be blocked high (a fresh match, so the
        // jab's pushback doesn't leave the dummy out of reach)
        match = NewLab();
        StartFighting(match, dummy);
        var sweep = new List<MatchEventKind>();
        for (int i = 0; i < 90; i++)
        {
            Tick(match, i < 2 ? InputButtons.Down | InputButtons.C : InputButtons.None, dummy);
            sweep.AddRange(match.Events.Select(e => e.Kind));
        }
        Assert.Contains(MatchEventKind.Guard, sweep);
        Assert.DoesNotContain(MatchEventKind.Hit, sweep);
        Assert.DoesNotContain(MatchEventKind.HeavyHit, sweep);
    }

    [Fact]
    public void Training_state_survives_rollback()
    {
        var match = NewLab();
        var dummy = new DummyController();
        StartFighting(match, dummy);
        Press(match, InputButtons.X, dummy, wait: 20);

        var saved = match.Save();
        uint checksum = match.Checksum();
        for (int i = 0; i < 60; i++)
            Tick(match, InputButtons.None, dummy);
        match.Restore(saved);

        Assert.Equal(checksum, match.Checksum());
    }
}
