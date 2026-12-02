using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// Projectiles, using the Cindrex Enforcer's Stun Round (down, down-forward, forward + light punch).
public class ProjectileTests
{
    private static Character Enforcer => TestContent.Enforcer.Value;
    private static Character Temper => TestContent.Temper.Value;

    private static Match NewMatch(Character p2, float p1X = -90, float p2X = 60) =>
        new(new StageDefinition { P1StartX = p1X, P2StartX = p2X }, new Fighter(Enforcer, 1, 1), new Fighter(p2, 2, 2),
            new MatchRules { PlayIntros = false });

    private static void TickUntilFighting(Match match)
    {
        for (int i = 0; i < 600 && match.Phase != MatchPhase.Fighting; i++)
            match.Tick(FighterInput.None, FighterInput.None);
        Assert.Equal(MatchPhase.Fighting, match.Phase);
    }

    // a quarter circle forward + light punch, for whoever's facing which way
    private static InputButtons StunRound(int tick, int start, InputButtons forward) => (tick - start) switch
    {
        0 => InputButtons.Down,
        1 => InputButtons.Down | forward,
        2 => forward,
        3 => forward | InputButtons.X,
        _ => InputButtons.None
    };

    private static List<MatchEventKind> Run(Match match, int ticks, Func<int, InputButtons>? p1 = null,
        Func<int, InputButtons>? p2 = null, Action<int>? each = null)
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

    [Fact]
    public void The_stun_round_flies_across_and_hits()
    {
        var match = NewMatch(Temper);
        TickUntilFighting(match);

        float? firstX = null, lastX = null;
        var events = Run(match, 90, p1: t => StunRound(t, 0, InputButtons.Right), each: _ =>
        {
            if (match.Projectiles.Count == 0)
                return;
            firstX ??= match.Projectiles[0].X.ToFloat();
            lastX = match.Projectiles[0].X.ToFloat();
        });

        Assert.Contains(MatchEventKind.ProjectileFired, events);
        Assert.NotNull(firstX);
        Assert.True(lastX > firstX + 20, "it should fly forward");
        Assert.Contains(MatchEventKind.Hit, events);
        Assert.True(match.P2.Life < match.P2.MaxLife);
        Assert.Empty(match.Projectiles); // used up on the hit
    }

    [Fact]
    public void Holding_back_blocks_it()
    {
        var match = NewMatch(Temper);
        TickUntilFighting(match);

        // P2 faces left, so back is Right
        var events = Run(match, 90, p1: t => StunRound(t, 0, InputButtons.Right), p2: _ => InputButtons.Right);

        Assert.Contains(MatchEventKind.Guard, events);
        Assert.DoesNotContain(MatchEventKind.Hit, events);
        Assert.True(match.P2.Life > match.P2.MaxLife - 45, "only chip damage gets through a block");
    }

    [Fact]
    public void It_goes_over_a_crouching_opponent()
    {
        var match = NewMatch(Temper);
        TickUntilFighting(match);

        var events = Run(match, 120, p1: t => StunRound(t, 0, InputButtons.Right), p2: _ => InputButtons.Down);

        Assert.Contains(MatchEventKind.ProjectileFired, events);
        Assert.DoesNotContain(MatchEventKind.Hit, events);
        Assert.Equal(match.P2.MaxLife, match.P2.Life);
        Assert.Empty(match.Projectiles); // flew off the screen
    }

    [Fact]
    public void Only_one_at_a_time()
    {
        var match = NewMatch(Temper);
        TickUntilFighting(match);

        // P2 ducks so the first one flies on; P1 tries again while it's still out, then again once it's gone
        int most = 0;
        var events = Run(match, 200,
            p1: t => StunRound(t, 0, InputButtons.Right) | StunRound(t, 45, InputButtons.Right) | StunRound(t, 150, InputButtons.Right),
            p2: _ => InputButtons.Down,
            each: _ => most = Math.Max(most, match.Projectiles.Count));

        Assert.Equal(1, most);
        Assert.Equal(2, events.Count(e => e == MatchEventKind.ProjectileFired));
    }

    [Fact]
    public void Two_that_meet_cancel_out()
    {
        var match = NewMatch(Enforcer);
        TickUntilFighting(match);

        // both fire at once; P2 faces left, so their forward is Left
        var events = Run(match, 90, p1: t => StunRound(t, 0, InputButtons.Right), p2: t => StunRound(t, 0, InputButtons.Left));

        Assert.Equal(2, events.Count(e => e == MatchEventKind.ProjectileFired));
        Assert.Contains(MatchEventKind.ProjectileClash, events);
        Assert.Equal(match.P1.MaxLife, match.P1.Life);
        Assert.Equal(match.P2.MaxLife, match.P2.Life);
    }

    [Fact]
    public void The_block_dummy_blocks_it()
    {
        var match = NewMatch(Temper);
        TickUntilFighting(match);
        var dummy = new DummyController { Mode = DummyMode.Block };

        var events = new List<MatchEventKind>();
        for (int i = 0; i < 90; i++)
        {
            match.Tick(new FighterInput(StunRound(i, 0, InputButtons.Right)), dummy.NextInput(match.P2, match.P1));
            events.AddRange(match.Events.Select(e => e.Kind));
        }

        Assert.Contains(MatchEventKind.Guard, events);
        Assert.DoesNotContain(MatchEventKind.Hit, events);
    }

    [Fact]
    public void Rollback_in_mid_flight_replays_the_same()
    {
        var match = NewMatch(Temper);
        TickUntilFighting(match);

        // until it's out and flying
        int tick = 0;
        while (match.Projectiles.Count == 0 && tick < 40)
        {
            match.Tick(new FighterInput(StunRound(tick, 0, InputButtons.Right)), FighterInput.None);
            tick++;
        }
        Assert.Single(match.Projectiles);

        var saved = match.Save();
        Run(match, 60);
        uint after = match.Checksum();

        match.Restore(saved);
        Assert.Single(match.Projectiles);
        Run(match, 60);
        Assert.Equal(after, match.Checksum());
    }

    [Fact]
    public void The_enforcer_has_it()
    {
        var shot = Enforcer.States.Values.Single(s => s.Name == "stun-round").Projectile;
        Assert.NotNull(shot);
        Assert.NotNull(Enforcer.FindAnimation(shot.Animation));
        Assert.True(Enforcer.FindAnimation(shot.Animation)!.Frames.All(f => f.AttackBoxes.Count > 0));
        Assert.Equal(45, shot.Hit.Damage);
    }
}
