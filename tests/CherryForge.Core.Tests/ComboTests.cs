using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using static CherryForge.Core.Tests.TestFights;

namespace CherryForge.Core.Tests;

// The combo rules - the same for every fighter - and every combo the move lists suggest, played the way a
// player would: each step's buttons go in as the move before it connects.
public class ComboTests
{
    private const InputButtons D = InputButtons.Down, R = InputButtons.Right, U = InputButtons.Up;
    private const InputButtons X = InputButtons.X, Y = InputButtons.Y;

    public static IEnumerable<object[]> EveryFighter => Fighters.Select(f => new object[] { f });

    // up close against Temper, who just stands there
    private static Match Close(string id) => NewMatch(Load(id), Load("temper"), -16, 16);

    // ---- the rules ---------------------------------------------------------------------------------

    [Fact]
    public void A_normal_that_connects_chains_into_a_stronger_one()
    {
        var played = Play(Close("temper"), new[] { "stand-x", "stand-y", "stand-z" });

        Assert.Equal(new[] { "stand-x", "stand-y", "stand-z" }, played.Moves);
        Assert.Equal(3, played.MostHits);
    }

    [Fact]
    public void It_doesnt_chain_into_a_weaker_one()
    {
        // the jab goes in as the heavy punch lands, but it's lighter, so nothing comes of it
        var played = Play(Close("temper"), new[] { "stand-z", "stand-x" });

        Assert.Equal(new[] { "stand-z" }, played.Moves);
    }

    [Fact]
    public void A_normal_that_misses_doesnt_chain()
    {
        // too far for the jab to reach: the straight pressed while it's out doesn't come out of it
        var match = NewMatch(Load("temper"), Load("temper"), -120, 120);
        var result = Run(match, 40, Inputs(X, InputButtons.None, InputButtons.None, Y));

        Assert.Equal(new[] { "stand-x" }, result.P1Moves);
    }

    [Fact]
    public void A_special_that_connects_cancels_into_the_forge_art_with_a_bar()
    {
        var match = Close("temper");
        match.P1.SetPower(Fighter.KiPerBar);
        var played = Play(match, new[] { "stand-y", "Breaker", "forge" });

        Assert.Contains("white-heat", played.Moves);
        Assert.True(played.MostHits >= 3, $"only {played.MostHits} hits in a row");
    }

    [Fact]
    public void Without_the_bar_the_special_is_where_it_ends()
    {
        var match = Close("temper");
        match.P1.SetPower(0);
        var played = Play(match, new[] { "stand-y", "Breaker", "forge" });

        Assert.Contains("breaker", played.Moves);
        Assert.DoesNotContain("white-heat", played.Moves);
    }

    [Fact]
    public void The_launcher_can_be_jumped_out_of()
    {
        var match = Close("temper");
        bool chasing = false;
        var played = Play(match, new[] { "crouch-z", "jump", "air-x", "air-y", "air-z" },
            each: () => chasing |= match.P1.IsAirborne && match.P2.State == FighterState.Fall);

        Assert.True(chasing, "never got up there after them");
        Assert.Equal(4, played.MostHits);
    }

    [Fact]
    public void After_two_moves_each_one_does_less()
    {
        // 25 and 45 in full, then the heavy punch's 70 at 90%
        var played = Play(Close("temper"), new[] { "stand-x", "stand-y", "stand-z" });

        Assert.Equal(new[] { 25, 45, 63 }, played.Damage);
    }

    [Fact]
    public void Scaling_never_goes_below_half()
    {
        Assert.Equal(Fighter.ScalingFloor, Math.Max(Fighter.ScalingFloor, 100 - Fighter.ScalingPerMove * 20));
        Assert.Equal(50, Fighter.ScalingFloor);
    }

    [Fact]
    public void The_counter_starts_again_once_they_get_free()
    {
        var match = Close("temper");
        var played = Play(match, new[] { "stand-x", "stand-y" });
        Assert.Equal(2, played.MostHits);

        Run(match, 90);
        Assert.False(match.P2.InCombo);

        Run(match, 20, Inputs(X));
        Assert.Equal(1, match.P2.ComboHits);
    }

    [Fact]
    public void A_combo_rolls_back()
    {
        var match = Close("temper");
        Run(match, 6, Inputs(X));
        var saved = match.Save();
        Play(match, new[] { "stand-y", "stand-z" });
        int hits = match.P2.ComboHits;
        uint checksum = match.Checksum();

        match.Restore(saved);
        Play(match, new[] { "stand-y", "stand-z" });
        Assert.Equal(hits, match.P2.ComboHits);
        Assert.Equal(checksum, match.Checksum());
    }

    // ---- the one meter ---------------------------------------------------------------------------------

    [Fact]
    public void Ki_is_the_one_meter()
    {
        var match = NewMatch(Load("temper"), Load("grind"));
        Assert.Equal(Fighter.MaxKi, match.P1.MaxPower);
        Assert.Equal(Fighter.StartingKi, match.P1.Ki);
        Assert.Equal(match.P1.Power, match.P1.Ki);

        match.P1.SetKi(2500);
        Assert.Equal(2500, match.P1.Power);
    }

    [Fact]
    public void Between_rounds_you_keep_your_ki_but_never_less_than_a_bar()
    {
        var match = NewMatch(Load("temper"), Load("grind"));
        match.P1.SetPower(2500);
        match.P1.ResetForRound(match.P1.X, 1, playIntro: false);
        Assert.Equal(2500, match.P1.Ki);

        match.P1.SetPower(0);
        match.P1.ResetForRound(match.P1.X, 1, playIntro: false);
        Assert.Equal(Fighter.StartingKi, match.P1.Ki);
    }

    [Fact]
    public void Landing_hits_builds_more_ki_than_taking_them()
    {
        var match = Close("temper");
        match.P1.SetPower(0);
        match.P2.SetPower(0);
        Play(match, new[] { "stand-x", "stand-y", "stand-z" });

        Assert.True(match.P1.Power > match.P2.Power, $"{match.P1.Power} landing them, {match.P2.Power} taking them");
        Assert.True(match.P2.Power > 0);
    }

    // ---- the move lists' combos ------------------------------------------------------------------------

    [Theory]
    [MemberData(nameof(EveryFighter))]
    public void Every_suggested_combo_really_combos(string id)
    {
        var fighter = Load(id);
        Assert.NotEmpty(fighter.Combos);
        foreach (var combo in fighter.Combos)
        {
            var match = Close(id);
            match.P1.SetPower(Fighter.KiPerBar);
            var played = Play(match, combo.Steps);

            int steps = combo.Steps.Count(s => s != "jump");
            Assert.True(played.MostHits >= steps, $"{id} \"{combo.Name}\": {played.MostHits} hits in a row out of {steps} ({string.Join(", ", played.Moves)})");
        }
    }

    [Fact]
    public void Every_fighter_suggests_a_chain_a_low_route_and_the_launcher()
    {
        foreach (var id in Fighters)
        {
            var steps = Load(id).Combos.Select(c => string.Join(" ", c.Steps)).ToList();
            Assert.Contains(steps, s => s.StartsWith("stand-x stand-y"));
            Assert.Contains(steps, s => s.StartsWith("crouch-"));
            Assert.Contains(steps, s => s.StartsWith("crouch-z jump air-"));
        }
    }

    // ---- playing a combo like a player -----------------------------------------------------------------

    private sealed record Played(List<string> Moves, int MostHits, List<int> Damage);

    // Each step goes in as the move before it connects: a special's motion is typed while that move's still
    // going and its button pressed as it lands, "jump" holds up-forward out of the launcher, and the air
    // normal after a jump goes in as soon as they're off the ground.
    private static Played Play(Match match, IReadOnlyList<string> steps, int ticks = 300, Action? each = null)
    {
        var fighter = match.P1;
        var victim = match.P2;
        var moves = new List<string>();
        var damage = new List<int>();
        int most = 0, lastHits = 0, life = victim.Life;

        int next = 0;                          // the step waiting to go in
        int countBefore = fighter.MoveCount;   // moves started before the last step went in
        var typing = new Queue<InputButtons>();
        var held = InputButtons.None;          // the motion's last direction, held until the button
        bool typed = false;
        // held on after a step goes in, until it takes: down for a crouching normal (the button often goes in
        // during hit stop, and the chain picks crouching or standing by what's held when it comes out), and
        // up-forward for the jump out of a launcher until they're off the ground
        var keep = InputButtons.None;
        int keepTicks = 0;

        for (int tick = 0; tick < ticks; tick++)
        {
            var input = InputButtons.None;
            if (next < steps.Count)
            {
                string step = steps[next];
                // a motion's typed once the move before it has started (so it can't turn that into something else)
                if (!typed && (next == 0 || fighter.MoveCount > countBefore || steps[next - 1] == "jump"))
                {
                    foreach (var direction in Motion(fighter.Character, step))
                        typing.Enqueue(direction);
                    typed = true;
                }

                bool previousIsJump = next > 0 && steps[next - 1] == "jump";
                bool ready = next == 0
                    || (previousIsJump ? fighter.State == FighterState.Air
                        : fighter.MoveCount > countBefore && fighter.MoveContact && fighter.State == FighterState.Attack);

                if (typing.Count > 0)
                {
                    held = typing.Dequeue();
                    input = held;
                }
                else if (ready && typed)
                {
                    if (step == "jump")
                        keep = U | R;
                    else
                    {
                        input = held | Button(fighter.Character, step);
                        keep = step.StartsWith("crouch-") ? D : InputButtons.None;
                    }
                    keepTicks = 40;
                    held = InputButtons.None;
                    countBefore = fighter.MoveCount;
                    next++;
                    typed = false;
                }
                else
                {
                    input = held;
                }

                // down stays held through crouching normals one after another, like anyone would, rather than
                // tapping it again (two taps would be a down-down special)
                if (next < steps.Count && steps[next].StartsWith("crouch-") && next > 0 && steps[next - 1].StartsWith("crouch-"))
                    input |= D;
            }
            bool taken = keep == (U | R) ? fighter.State == FighterState.Air : fighter.MoveCount > countBefore;
            if (keep != InputButtons.None && keepTicks > 0 && !taken)
            {
                input |= keep;
                keepTicks--;
            }
            else
            {
                keep = InputButtons.None;
            }

            match.Tick(new FighterInput(input), FighterInput.None);
            if (fighter.State == FighterState.Attack && fighter.StateTime == 0 && fighter.ActiveState is { } state)
                moves.Add(state.Name);
            if (victim.InCombo && victim.ComboHits > lastHits)
            {
                damage.Add(life - victim.Life);
                most = Math.Max(most, victim.ComboHits);
            }
            lastHits = victim.InCombo ? victim.ComboHits : 0;
            life = victim.Life;
            each?.Invoke();
        }
        return new Played(moves, most, damage);
    }

    // the directions a step's motion is typed with, facing right (none for a normal, Forge or a jump)
    private static IEnumerable<InputButtons> Motion(Character fighter, string step)
    {
        var special = fighter.SpecialMoves.FirstOrDefault(m => m.CommandName == step);
        var command = special?.Commands.FirstOrDefault(c => c.HasMotion);
        if (command == null)
            yield break;
        int last = 0;
        foreach (var part in command.Steps.Where(s => s.Direction != 0))
        {
            // the same direction twice (down, down) needs letting go in between
            if (part.Direction == last)
                yield return InputButtons.None;
            yield return Direction(part.Direction);
            last = part.Direction;
        }
    }

    // the button a step ends on: a normal's, a special's, or Forge
    private static InputButtons Button(Character fighter, string step)
    {
        if (step == "forge")
            return InputButtons.Forge;
        var special = fighter.SpecialMoves.FirstOrDefault(m => m.CommandName == step);
        if (special?.Commands.FirstOrDefault(c => c.HasMotion) is { } command)
            return command.Steps.Where(s => s.Direction == 0).Aggregate(InputButtons.None, (all, s) => all | s.Buttons);
        var parts = step.Split('-');
        if (parts.Length == 2 && parts[0] is "stand" or "crouch" or "air" && parts[1].Length == 1)
        {
            var button = parts[1] switch
            {
                "x" => InputButtons.X, "y" => InputButtons.Y, "z" => InputButtons.Z,
                "a" => InputButtons.A, "b" => InputButtons.B, _ => InputButtons.C
            };
            return parts[0] == "crouch" ? button | D : button;
        }
        return InputButtons.None;
    }

    private static InputButtons Direction(int numpad) => numpad switch
    {
        1 => D | InputButtons.Left,
        2 => D,
        3 => D | R,
        4 => InputButtons.Left,
        6 => R,
        7 => U | InputButtons.Left,
        8 => U,
        9 => U | R,
        _ => InputButtons.None
    };
}
