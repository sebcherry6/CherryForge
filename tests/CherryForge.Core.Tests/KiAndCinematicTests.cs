using CherryForge.Core.Fight;
using static CherryForge.Core.Tests.TestFights;

namespace CherryForge.Core.Tests;

// The ki bar (powering up, blasts, beams) and the cinematics Heartfires and Meltdowns turn into.
public class KiAndCinematicTests
{
    private const InputButtons D = InputButtons.Down;
    private const InputButtons R = InputButtons.Right;
    private const InputButtons L = InputButtons.Left;
    private const InputButtons Forge = InputButtons.Forge;

    public static IEnumerable<object[]> Playable =>
        Fighters.Where(f => f != "cindrex-enforcer").Select(f => new object[] { f });

    // ---- ki ----------------------------------------------------------------------------------------

    [Fact]
    public void Holding_forge_and_down_powers_up()
    {
        var match = NewMatch(Load("temper"), Load("grind"), -100, 100);
        int before = match.P1.Ki;

        Run(match, 60, _ => D | Forge);
        Assert.Equal(FighterState.Charge, match.P1.State);
        Assert.True(match.P1.Ki >= before + Fighter.ChargeRate * 50, $"only got to {match.P1.Ki}");

        Run(match, 5);
        Assert.NotEqual(FighterState.Charge, match.P1.State);
    }

    [Fact]
    public void Powering_up_stops_at_four_bars_and_leaves_you_open()
    {
        var match = NewMatch(Load("temper"), Load("grind"), -20, 20);
        match.P1.SetKi(Fighter.MaxKi - 10);

        // P2 jabs while P1 is powering up: it lands, because charging can't block
        var result = Run(match, 40, _ => D | Forge | L, i => i == 10 ? InputButtons.X : InputButtons.None);
        Assert.Equal(Fighter.MaxKi, match.P1.Ki);
        Assert.Contains(MatchEventKind.Hit, result.Events);
    }

    [Theory]
    [MemberData(nameof(Playable))]
    public void A_ki_blast_costs_a_bar_and_flies(string id)
    {
        var match = NewMatch(Load(id), Load("grind"), -100, 100);
        Assert.Equal(Fighter.StartingKi, match.P1.Ki);

        bool energy = false;
        var result = Run(match, 40, Inputs(D, R, R | Forge),
            each: _ => energy |= match.Projectiles.Any(p => p.Definition.Energy is { IsBeam: false }));

        Assert.Contains("ki-blast", result.P1Moves);
        Assert.True(energy, "no ball of ki came out");
        // the bar's gone (landing it builds a little back)
        Assert.True(match.P1.Ki < Fighter.KiPerBar, $"still had {match.P1.Ki} ki");
    }

    [Fact]
    public void No_ki_no_blast()
    {
        var match = NewMatch(Load("temper"), Load("grind"), -100, 100);
        match.P1.SetKi(500);

        var result = Run(match, 40, Inputs(D, R, R | Forge));
        Assert.DoesNotContain("ki-blast", result.P1Moves);
    }

    [Fact]
    public void A_beam_keeps_hitting()
    {
        var match = NewMatch(Load("arc"), Load("grind"), -100, 100);
        match.P1.SetKi(Fighter.MaxKi);
        int life = match.P2.Life;

        var result = Run(match, 150, Inputs(D, L, R, R | Forge));

        Assert.Contains("ki-beam", result.P1Moves);
        int hits = result.Events.Count(e => e is MatchEventKind.Hit or MatchEventKind.HeavyHit);
        Assert.True(hits >= 3, $"the beam only hit {hits} times");
        Assert.True(life - match.P2.Life >= 90, $"the beam only did {life - match.P2.Life}");
        // two bars, and its hits build a little back
        Assert.InRange(match.P1.Ki, Fighter.MaxKi - 2000, Fighter.MaxKi - 1001);
    }

    [Theory]
    [MemberData(nameof(Playable))]
    public void Ki_comes_out_of_the_hands_and_gathers_there_first(string id)
    {
        var fighter = Load(id);
        foreach (var name in new[] { "ki-blast", "ki-beam" })
        {
            var shot = fighter.States.Values.Single(s => s.Name == name).Projectile!;
            // in front of them at chest height, where the palms are - not floating somewhere ahead
            Assert.InRange(shot.OffsetX, 140, 260);
            Assert.InRange(shot.OffsetY, -320, -220);
            Assert.NotNull(shot.Energy!.Gather);
        }
    }

    [Fact]
    public void A_beam_stays_in_the_hands_and_stops_when_they_let_go()
    {
        var match = NewMatch(Load("temper"), Load("grind"), -150, 150);
        match.P1.SetKi(Fighter.MaxKi);

        bool followed = false;
        Run(match, 200, Inputs(D, L, R, R | Forge), each: _ =>
        {
            foreach (var beam in match.Projectiles.Where(p => p.Definition.Energy is { IsBeam: true }))
            {
                var hands = match.P1.X + Numerics.Fix.FromFloat(beam.Definition.OffsetX) * match.P1.Scale * match.P1.Facing;
                Assert.Equal(hands, beam.StartX);
                followed = true;
            }
        });

        Assert.True(followed, "the beam never came out");
        Assert.NotEqual(FighterState.Attack, match.P1.State);
        Assert.DoesNotContain(match.Projectiles, p => p.Definition.Energy is { IsBeam: true });
    }

    [Fact]
    public void A_blast_meets_a_beam_and_the_beam_wins()
    {
        var match = NewMatch(Load("temper"), Load("grind"), -120, 120);
        match.P1.SetKi(Fighter.MaxKi);

        // P1 beams, and P2 throws a blast back as the beam comes out (P2 faces left, so its forward is left)
        var result = Run(match, 140, Inputs(D, L, R, R | Forge),
            i => i switch { 30 => D, 31 => L, 32 => L | Forge, _ => InputButtons.None });

        Assert.Contains(MatchEventKind.ProjectileClash, result.Events);
        Assert.True(match.P2.Life < match.P2.MaxLife, "the beam should have carried on through and hit");
    }

    [Fact]
    public void Ki_comes_back_with_a_rollback()
    {
        var match = NewMatch(Load("temper"), Load("grind"), -100, 100);
        var saved = match.Save();
        Run(match, 30, _ => D | Forge);
        int charged = match.P1.Ki;
        uint checksum = match.Checksum();

        match.Restore(saved);
        Assert.Equal(Fighter.StartingKi, match.P1.Ki);
        Run(match, 30, _ => D | Forge);
        Assert.Equal(charged, match.P1.Ki);
        Assert.Equal(checksum, match.Checksum());
    }

    // ---- cinematics --------------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(Playable))]
    public void Every_heartfire_and_meltdown_plays_out_as_a_cinematic(string id)
    {
        var fighter = Load(id);
        var heartfire = fighter.SpecialMoves.Single(m => m.RequiredPower == 3000);
        var meltdown = fighter.SpecialMoves.Single(m => m.IsMeltdown);

        foreach (var move in new[] { heartfire, meltdown })
        {
            var cinematic = fighter.States[move.StateNumber].Cinematic;
            Assert.NotNull(cinematic);
            Assert.True(cinematic!.Beats.Count >= 5, $"{id}: {move.CommandName} only has {cinematic.Beats.Count} beats");
            // everything the attacker plays is one of their own animations
            Assert.All(cinematic.Beats.Where(b => b.Attacker >= 0), b => Assert.NotNull(fighter.FindAnimation(b.Attacker)));
        }
    }

    [Fact]
    public void A_heartfire_that_lands_plays_its_cinematic_and_launches_them()
    {
        var match = NewMatch(Load("temper"), Load("grind"), -20, 20, fullMeters: true);

        Run(match, 1, _ => Forge);
        for (int i = 0; i < 200 && !match.InCinematic; i++)
            match.Tick(FighterInput.None, FighterInput.None);
        Assert.True(match.InCinematic, "the Heartfire never landed");
        Assert.Equal(FighterState.Cinematic, match.P2.State);
        int life = match.P2.Life;
        int clock = match.TimeLeft;

        int ticks = 0;
        while (match.InCinematic && ticks++ < 600)
        {
            // nothing the players press does anything while it plays
            match.Tick(new FighterInput(InputButtons.X | L), new FighterInput(InputButtons.Z | R));
        }

        Assert.False(match.InCinematic);
        Assert.InRange(ticks, 120, 600);
        Assert.Equal(FighterState.Fall, match.P2.State);
        Assert.True(life - match.P2.Life >= 150, $"the sequence only did {life - match.P2.Life}");
        Assert.Equal(clock, match.TimeLeft);
    }

    [Fact]
    public void Rolling_back_through_a_cinematic_replays_it_exactly()
    {
        var match = NewMatch(Load("hamon"), Load("kiln"), -20, 20, fullMeters: true);
        Run(match, 1, _ => Forge);
        for (int i = 0; i < 200 && !match.InCinematic; i++)
            match.Tick(FighterInput.None, FighterInput.None);
        Assert.True(match.InCinematic);

        var saved = match.Save();
        var checksums = new List<uint>();
        for (int i = 0; i < 150; i++)
        {
            match.Tick(FighterInput.None, FighterInput.None);
            checksums.Add(match.Checksum());
        }

        match.Restore(saved);
        Assert.True(match.InCinematic);
        for (int i = 0; i < 150; i++)
        {
            match.Tick(FighterInput.None, FighterInput.None);
            Assert.Equal(checksums[i], match.Checksum());
        }
    }

    [Fact]
    public void A_meltdown_plays_its_cinematic_then_finishes_them()
    {
        var match = NewMatch(Load("temper"), Load("grind"), -20, 20);

        // P2 drops dead as soon as each round starts, so P1 wins the match
        for (int i = 0; i < 5000 && match.Phase != MatchPhase.Meltdown; i++)
        {
            if (match.Phase == MatchPhase.Fighting && !match.P2.IsKnockedOut)
                match.P2.TakeCinematicDamage(10000, match.P1, canKill: true);
            match.Tick(FighterInput.None, FighterInput.None);
        }
        Assert.Equal(MatchPhase.Meltdown, match.Phase);
        Assert.True(match.StrikeWhileHot);

        // Tempered: forward, down, forward + LP
        var forward = match.P2.X > match.P1.X ? R : L;
        Run(match, 4, Inputs(forward, D, forward, forward | InputButtons.X));

        bool played = false;
        for (int i = 0; i < 2000 && match.Phase != MatchPhase.MatchOver; i++)
        {
            match.Tick(FighterInput.None, FighterInput.None);
            played |= match.InCinematic;
        }

        Assert.True(played, "the Meltdown never turned into its sequence");
        Assert.Equal("shatter", match.FinishEffect);
        Assert.Same(match.P1, match.MatchWinner);
    }
}
