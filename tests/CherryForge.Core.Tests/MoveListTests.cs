using CherryForge.Core.Characters;
using CherryForge.Core.Cmd;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// The pause menu's move list, built from each fighter's own data.
public class MoveListTests
{
    private static MoveListEntry Find(Character fighter, string section, string name) =>
        MoveList.For(fighter).Single(s => s.Title == section).Entries.Single(e => e.Name == name);

    [Fact]
    public void Inputs_are_written_with_arrows_and_button_names()
    {
        Assert.Equal("↓ ↘ → + LP", MoveList.Input(CommandDefinition.Parse("", "D, DF, F, x", 15)));
        Assert.Equal("↓ ↙ ← + MK", MoveList.Input(CommandDefinition.Parse("", "D, DB, B, b", 15)));
        Assert.Equal("→ →", MoveList.Input(CommandDefinition.Parse("", "F, F", 10)));
        Assert.Equal("FORGE", MoveList.Input(CommandDefinition.Parse("", "forge", 1)));
        Assert.Equal("LP + LK", MoveList.Buttons(InputButtons.X | InputButtons.A));
        Assert.Equal("↓ + LK", MoveList.NormalInput("crouch-a"));
        Assert.Equal("HP", MoveList.NormalInput("stand-z"));
    }

    [Fact]
    public void Temper_s_list_has_his_specials_meter_moves_and_meltdown()
    {
        var temper = TestContent.Temper.Value;

        Assert.Equal("↓ → + LP", Find(temper, "SPECIALS", "Breaker").Input);
        Assert.Equal("↓ ↓ + MP", Find(temper, "SPECIALS", "Overdrive").Input);

        var whiteHeat = Find(temper, "FORGE ARTS & HEARTFIRE", "White Heat");
        Assert.Equal("↓ ← + LP  or  FORGE", whiteHeat.Input);
        Assert.Equal("1 BAR", whiteHeat.Cost);
        Assert.Equal("3 BARS", Find(temper, "FORGE ARTS & HEARTFIRE", "Protocol Breach").Cost);

        Assert.Equal("→ ↓ → + LP", Find(temper, "MELTDOWN", "Tempered").Input);
    }

    [Fact]
    public void The_basics_cover_blocking_throws_and_the_forge_button()
    {
        var temper = TestContent.Temper.Value;
        var basics = MoveList.For(temper).Single(s => s.Title == "THE BASICS").Entries.Select(e => e.Name).ToList();

        Assert.Contains("Dash", basics);
        Assert.Contains("Block", basics);
        Assert.Contains("Throw", basics);
        Assert.Contains("Back throw", basics);
        Assert.Contains("Throw escape", basics);
        Assert.Contains("Forge", basics);
        Assert.Equal("LP + LK", Find(temper, "THE BASICS", "Throw").Input);

        // dashes are in the basics, not with the specials
        Assert.DoesNotContain(MoveList.For(temper).Single(s => s.Title == "SPECIALS").Entries, e => e.Name == "Dash");
    }

    [Fact]
    public void Combos_are_written_out_step_by_step()
    {
        var combo = Find(TestContent.Temper.Value, "COMBOS TO TRY", "Low route");
        Assert.Equal("↓ + LK  >  ↓ + MK  >  ↓ → + LP", combo.Input);

        var forge = Find(TestContent.Grind.Value, "COMBOS TO TRY", "Knuckle Furnace finish");
        Assert.Equal("LP  >  MP  >  ↓ → + LP  >  FORGE", forge.Input);

        // up out of the launcher, then the air chain is just the buttons
        var launch = Find(TestContent.Temper.Value, "COMBOS TO TRY", "Launch");
        Assert.Equal("↓ + HP  >  ↑  >  LP  >  MP  >  HP", launch.Input);
    }

    [Fact]
    public void Every_fighter_s_combos_name_real_moves()
    {
        foreach (var fighter in new[] { TestContent.Temper.Value, TestContent.Grind.Value, TestContent.Arc.Value,
                     TestContent.Kiln.Value, TestContent.Enforcer.Value })
        {
            Assert.NotEmpty(fighter.Combos);
            foreach (var step in fighter.Combos.SelectMany(c => c.Steps))
            {
                bool known = step is "forge" or "jump"
                    || fighter.SpecialMoves.Any(m => m.CommandName == step)
                    || fighter.States.Values.Any(s => s.Name == step);
                Assert.True(known, $"{fighter.Id}: combo step \"{step}\" isn't one of its moves");
            }
        }
    }

    [Fact]
    public void Temper_s_low_into_palm_combo_actually_combos()
    {
        var temper = TestContent.Temper.Value;
        var match = new Match(new StageDefinition { P1StartX = -20, P2StartX = 20 }, new Fighter(temper, 1, 1), new Fighter(temper, 2, 2),
            new MatchRules { PlayIntros = false });
        for (int i = 0; i < 600 && match.Phase != MatchPhase.Fighting; i++)
            match.Tick(FighterInput.None, FighterInput.None);

        // crouching light kick, then down, down-forward, forward + light punch while it hits
        var inputs = new[]
        {
            InputButtons.Down | InputButtons.A, InputButtons.Down, InputButtons.Down | InputButtons.Right,
            InputButtons.Right, InputButtons.Right | InputButtons.X
        };
        int hits = 0;
        bool breaker = false, recoveredBetween = false, hitOnce = false;
        for (int i = 0; i < 90; i++)
        {
            match.Tick(new FighterInput(i < inputs.Length ? inputs[i] : InputButtons.None), FighterInput.None);
            hits += match.Events.Count(e => e.Kind is MatchEventKind.Hit or MatchEventKind.HeavyHit);
            breaker |= match.P1.ActiveState?.Name == "breaker";
            hitOnce |= hits == 1;
            if (hits == 1 && match.P2.IsNeutral)
                recoveredBetween = true;
        }

        Assert.True(hitOnce, "the low kick didn't land");
        Assert.True(breaker, "Breaker didn't come out of the low kick");
        Assert.Equal(2, hits);
        Assert.False(recoveredBetween, "they got free between the hits, so it isn't a combo");
    }

    [Fact]
    public void The_enforcer_shows_his_stun_round_and_is_on_the_combat_lab_grid()
    {
        var enforcer = TestContent.Enforcer.Value;
        Assert.Equal("↓ → + LP", Find(enforcer, "SPECIALS", "Stun Round").Input);

        var fighters = new[] { TestContent.Temper.Value, enforcer };
        Assert.DoesNotContain(Roster.Arrange(null, fighters), e => e.Character == enforcer);
        Assert.Contains(Roster.Arrange(null, fighters, includeNpcs: true), e => e.Character == enforcer);
    }
}
