using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Numerics;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// Arc and Kiln's greyboxes, and the two things Kiln brought to the engine: armour and command grabs.
public class ArcAndKilnTests
{
    private static Character Arc => TestContent.Arc.Value;
    private static Character Kiln => TestContent.Kiln.Value;
    private static Character Temper => TestContent.Temper.Value;

    private static Character ById(string id) => id == "arc" ? Arc : Kiln;

    private static Match NewMatch(Character p1, Character p2, float p1X = -20, float p2X = 20)
    {
        var match = new Match(new StageDefinition { P1StartX = p1X, P2StartX = p2X }, new Fighter(p1, 1, 1), new Fighter(p2, 2, 2),
            new MatchRules { PlayIntros = false });
        for (int i = 0; i < 600 && match.Phase != MatchPhase.Fighting; i++)
            match.Tick(FighterInput.None, FighterInput.None);
        Assert.Equal(MatchPhase.Fighting, match.Phase);
        return match;
    }

    // what happened while the match ran: the events, and the names of the moves each side started
    private sealed record Result(List<MatchEventKind> Events, List<string> P1Moves, List<string> P2Moves);

    private static Result Run(Match match, int ticks, Func<int, InputButtons>? p1 = null, Func<int, InputButtons>? p2 = null,
        Action<int>? each = null)
    {
        var result = new Result(new(), new(), new());
        for (int i = 0; i < ticks; i++)
        {
            match.Tick(new FighterInput(p1?.Invoke(i) ?? InputButtons.None), new FighterInput(p2?.Invoke(i) ?? InputButtons.None));
            result.Events.AddRange(match.Events.Select(e => e.Kind));
            Note(match.P1, result.P1Moves);
            Note(match.P2, result.P2Moves);
            each?.Invoke(i);
        }
        return result;
    }

    private static void Note(Fighter fighter, List<string> moves)
    {
        if (fighter.State == FighterState.Attack && fighter.StateTime == 0 && fighter.ActiveState is { } state)
            moves.Add(state.Name);
    }

    // one input per tick from the list, then nothing
    private static Func<int, InputButtons> Inputs(params InputButtons[] inputs) =>
        i => i < inputs.Length ? inputs[i] : InputButtons.None;

    private const InputButtons U = InputButtons.Up, D = InputButtons.Down, L = InputButtons.Left, R = InputButtons.Right;
    private const InputButtons X = InputButtons.X, Y = InputButtons.Y, A = InputButtons.A;

    // ---- both of them ------------------------------------------------------------------------

    [Theory]
    [InlineData("arc", "ARC", "Tess Okoro")]
    [InlineData("kiln", "KILN", "Otto Brennan")]
    public void They_are_on_the_roster_and_playable(string id, string forgeName, string realName)
    {
        var fighter = ById(id);
        Assert.Equal(id, fighter.Id);
        Assert.Equal(forgeName, fighter.Profile.ForgeName);
        Assert.Equal(realName, fighter.Profile.RealName);
        Assert.False(fighter.Profile.Npc);
        Assert.False(string.IsNullOrWhiteSpace(fighter.Profile.Bio));

        var roster = Roster.Arrange(TestContent.PathTo("roster.json"), new[] { Temper, fighter });
        var slot = Assert.Single(roster, e => e.Name == forgeName);
        Assert.False(slot.IsLocked);
        Assert.Same(fighter, slot.Character);
    }

    [Theory]
    [InlineData("arc")]
    [InlineData("kiln")]
    public void They_are_drawn_at_hd_size_and_every_hit_has_a_hitbox(string id)
    {
        var fighter = ById(id);
        Assert.Equal(Fix.One / 4, new Fighter(fighter, 1, 1).Scale);
        foreach (var (name, number) in StandardNames.Animations)
            Assert.True(fighter.FindAnimation(number) != null, $"{id} has no \"{name}\" animation");

        foreach (var state in fighter.States.Values)
        {
            var animation = fighter.FindAnimation(state.Anim ?? state.Number);
            Assert.NotNull(animation);
            foreach (var hit in state.HitDefs)
            {
                var frame = animation!.Frames[hit.ActivationElement - 1];
                Assert.True(frame.AttackBoxes.Count > 0, $"{id} {state.Name}: hit on frame {hit.ActivationElement} has no hitbox");
            }
        }
    }

    [Theory]
    [InlineData("arc", "Blackout", "Overcurrent", "Grounded")]
    [InlineData("kiln", "Kiln Door", "Firing Line", "Glaze")]
    public void Their_meter_moves_and_meltdowns_are_set_up(string id, string heartfire, string forgeArt, string meltdown)
    {
        var fighter = ById(id);
        int PowerFor(string name) => Assert.Single(fighter.SpecialMoves, m => m.CommandName == name).RequiredPower;

        Assert.Equal(3000, PowerFor(heartfire));
        Assert.Equal(1000, PowerFor(forgeArt));
        var finisher = Assert.Single(fighter.SpecialMoves, m => m.IsMeltdown);
        Assert.Equal(meltdown, finisher.CommandName);
        Assert.NotNull(fighter.States[finisher.StateNumber].Finish);
    }

    [Theory]
    [InlineData("arc", InputButtons.Right, "live-wire")]
    [InlineData("arc", InputButtons.Left, "ground-fault")]
    [InlineData("arc", InputButtons.Down, "flashover")]
    [InlineData("kiln", InputButtons.Right, "firebrick")]
    [InlineData("kiln", InputButtons.Left, "bulwark")]
    [InlineData("kiln", InputButtons.Down, "stoke")]
    public void Simple_inputs_give_each_direction_a_special(string id, InputButtons direction, string move)
    {
        var match = NewMatch(ById(id), Temper, -60, 60);
        match.P1.SimpleInputs = true;

        var result = Run(match, 30, p1: Inputs(direction, direction | InputButtons.Forge));

        Assert.Equal(move, result.P1Moves.FirstOrDefault());
    }

    [Theory]
    [InlineData("arc")]
    [InlineData("kiln")]
    public void They_fight_the_same_way_every_time(string id)
    {
        // armour, command grabs and projectiles all have to survive rollback
        Match NewFight() => new(new StageDefinition(), new Fighter(ById(id), 1, 1), new Fighter(id == "arc" ? Kiln : Arc, 2, 1));
        var first = NewFight();
        var second = NewFight();
        var cpu1 = CpuController.For(CpuLevel.Hard, 31);
        var cpu2 = CpuController.For(CpuLevel.Hard, 32);

        for (int tick = 0; tick < 2500; tick++)
        {
            var p1 = cpu1.NextInput(first.P1, first.P2);
            var p2 = cpu2.NextInput(first.P2, first.P1);
            first.Tick(p1, p2);
            second.Tick(p1, p2);
            Assert.True(first.Checksum() == second.Checksum(), $"the fights went different ways on tick {tick}");

            // and halfway, jump back and replay a stretch
            if (tick == 1200)
            {
                var saved = first.Save();
                var before = first.Checksum();
                first.Tick(p1, p2);
                first.Restore(saved);
                Assert.Equal(before, first.Checksum());
            }
        }

        Assert.True(first.P1.Life < first.P1.MaxLife || first.P2.Life < first.P2.MaxLife || first.RoundNumber > 1);
    }

    // ---- Arc ---------------------------------------------------------------------------------

    [Fact]
    public void Arc_is_the_fastest_and_kiln_the_toughest()
    {
        var fighters = new[] { Temper, TestContent.Grind.Value, Arc, Kiln };
        Assert.Equal(Arc, fighters.MaxBy(WalkSpeed));
        Assert.Equal(Kiln, fighters.MaxBy(f => new Fighter(f, 1, 1).MaxLife));
        Assert.Equal(Arc, fighters.MinBy(f => new Fighter(f, 1, 1).MaxLife));

        static float WalkSpeed(Character fighter)
        {
            var match = new Match(new StageDefinition { P1StartX = -100, P2StartX = 150 }, new Fighter(fighter, 1, 1),
                new Fighter(fighter, 2, 2), new MatchRules { PlayIntros = false });
            for (int i = 0; i < 600 && match.Phase != MatchPhase.Fighting; i++)
                match.Tick(FighterInput.None, FighterInput.None);
            var start = match.P1.X;
            for (int i = 0; i < 30; i++)
                match.Tick(new FighterInput(R), FighterInput.None);
            return (match.P1.X - start).ToFloat();
        }
    }

    [Fact]
    public void Live_wire_crosses_the_gap_and_hits()
    {
        var match = NewMatch(Arc, Temper, -45, 45);
        var start = match.P1.X;

        var result = Run(match, 40, p1: Inputs(D, D | R, R, R | X));

        Assert.Equal("live-wire", result.P1Moves.FirstOrDefault());
        Assert.True(match.P1.X - start > 30, "she should have dashed in");
        Assert.True(match.P2.Life < match.P2.MaxLife, "the punch didn't land");
    }

    [Fact]
    public void Ground_fault_goes_under_a_standing_block_and_trips_them()
    {
        var match = NewMatch(Arc, Temper, -30, 30);
        bool tripped = false;

        // Temper holds back (right, he's facing left) - a standing block
        var result = Run(match, 50, p1: Inputs(D, D | L, L, L | A), p2: _ => R,
            each: _ => tripped |= match.P2.State == FighterState.Fall);

        Assert.Equal("ground-fault", result.P1Moves.FirstOrDefault());
        Assert.DoesNotContain(MatchEventKind.Guard, result.Events);
        Assert.True(tripped, "they should have been knocked off their feet");
    }

    [Fact]
    public void Flashover_has_to_be_blocked_standing()
    {
        var flashover = Arc.States.Values.Single(s => s.Name == "flashover");
        var hit = Assert.Single(flashover.HitDefs);
        Assert.True(hit.CanBeGuarded('H'));
        Assert.False(hit.CanBeGuarded('L'));
    }

    [Fact]
    public void Lightning_rod_only_comes_out_in_the_air()
    {
        var match = NewMatch(Arc, Temper, -80, 80);
        var jump = Run(match, 60, p1: i => i < 3 ? U | R : i switch { 10 => D, 11 => D | R, 12 => R, 13 => R | A, _ => InputButtons.None });
        Assert.Contains("lightning-rod", jump.P1Moves);

        var ground = NewMatch(Arc, Temper, -80, 80);
        var standing = Run(ground, 30, p1: Inputs(D, D | R, R, R | A));
        Assert.DoesNotContain("lightning-rod", standing.P1Moves);
    }

    // ---- Kiln: armour ----------------------------------------------------------------------------

    // Kiln (P2, facing left) starts Bulwark; Temper jabs into it a few ticks later
    private static (Match Match, Result Result) JabIntoBulwark(int kilnLife = 0)
    {
        var match = NewMatch(Temper, Kiln, -20, 20);
        if (kilnLife > 0)
            match.P2.SetLife(kilnLife);

        int jabAt = -1;
        var result = Run(match, 80,
            p1: i => i == jabAt ? X : InputButtons.None,
            p2: Inputs(D, D | R, R, R | Y),
            each: i =>
            {
                if (jabAt < 0 && match.P2.ActiveState?.Name == "bulwark")
                    jabAt = i + 2;
            });
        return (match, result);
    }

    [Fact]
    public void Armour_takes_the_hit_and_keeps_going()
    {
        var (match, result) = JabIntoBulwark();

        Assert.Contains("bulwark", result.P2Moves);
        Assert.Contains(MatchEventKind.Armour, result.Events);
        Assert.True(match.P2.Life < match.P2.MaxLife, "the jab should still do its damage");
        Assert.True(match.P1.Life < match.P1.MaxLife, "the charge should have gone through and hit Temper");
        Assert.DoesNotContain(MatchEventKind.Hit, result.Events.TakeWhile(e => e != MatchEventKind.Armour));
    }

    [Fact]
    public void Armour_doesnt_save_you_from_the_last_hit()
    {
        var (match, result) = JabIntoBulwark(kilnLife: 1);

        Assert.DoesNotContain(MatchEventKind.Armour, result.Events);
        Assert.True(match.P2.IsKnockedOut);
    }

    [Fact]
    public void Armoured_moves_say_so_in_the_file()
    {
        var bulwark = Kiln.States.Values.Single(s => s.Name == "bulwark");
        Assert.Equal(1, bulwark.Armour!.Hits);
        Assert.Equal(2, Kiln.States.Values.Single(s => s.Name == "bulwark-ex").Armour!.Hits);
        Assert.Null(Temper.States.Values.Single(s => s.Name == "breaker").Armour);
    }

    // ---- Kiln: the command grab and the brick --------------------------------------------------

    [Fact]
    public void Kiln_lock_cant_be_escaped()
    {
        var match = NewMatch(Kiln, Temper, -20, 20);
        bool held = false;

        // half-circle forward + light kick; Temper mashes the throw escape the whole time he's held
        var result = Run(match, 120,
            p1: Inputs(L, L | D, D, D | R, R | A),
            p2: i => match.P2.State == FighterState.Thrown && i % 2 == 0 ? X | A : InputButtons.None,
            each: _ => held |= match.P2.State == FighterState.Thrown);

        Assert.Contains("kiln-lock", result.P1Moves);
        Assert.True(held, "the grab never caught him");
        Assert.DoesNotContain(MatchEventKind.ThrowEscape, result.Events);
        Assert.True(match.P2.MaxLife - match.P2.Life >= 150, "a command grab should hurt more than a throw");
    }

    [Fact]
    public void An_ordinary_throw_can_still_be_escaped()
    {
        var match = NewMatch(Kiln, Temper, -20, 20);

        var result = Run(match, 60, p1: Inputs(X | A),
            p2: i => match.P2.State == FighterState.Thrown && i % 2 == 0 ? X | A : InputButtons.None);

        Assert.Contains(MatchEventKind.ThrowEscape, result.Events);
    }

    [Fact]
    public void Firebrick_flies_across_and_burns()
    {
        var match = NewMatch(Kiln, Temper, -100, 100);

        var result = Run(match, 160, p1: Inputs(D, D | R, R, R | X));

        Assert.Contains("firebrick", result.P1Moves);
        Assert.Contains(MatchEventKind.ProjectileFired, result.Events);
        Assert.True(match.P2.Life < match.P2.MaxLife, "the brick never got there");
    }

    [Fact]
    public void Stoke_makes_him_harder_to_hurt()
    {
        var stoke = Kiln.States.Values.Single(s => s.Name == "stoke");
        Assert.True(stoke.Buff!.DefencePercent > 100);
        Assert.True(stoke.Buff.Ticks >= 300);
    }

    [Fact]
    public void The_move_list_explains_kilns_moves()
    {
        var specials = MoveList.For(Kiln).Single(s => s.Title == "SPECIALS").Entries;
        Assert.Contains("can't be escaped", specials.Single(e => e.Name == "Kiln Lock").Note);
        Assert.Contains("Armoured", specials.Single(e => e.Name == "Bulwark").Note);
        Assert.Equal("← ↙ ↓ ↘ → + LK", specials.Single(e => e.Name == "Kiln Lock").Input);
    }
}
