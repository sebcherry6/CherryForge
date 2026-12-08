using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// Shared helpers for tests that play out a few seconds of a fight with scripted inputs.
internal static class TestFights
{
    public static readonly string[] Fighters =
        { "temper", "arc", "kiln", "hamon", "grind", "solder", "quench", "alloy", "flux", "anvil", "cindrex-enforcer", "crucible" };

    private static readonly Dictionary<string, Character> Loaded = new();

    public static Character Load(string id)
    {
        lock (Loaded)
        {
            if (!Loaded.TryGetValue(id, out var fighter))
                Loaded[id] = fighter = Character.Load(TestContent.PathTo("fighters", id, "fighter.json"));
            return fighter;
        }
    }

    // a match with no intros, ticked on until both fighters can move
    public static Match NewMatch(Character p1, Character p2, float p1X = -20, float p2X = 20, bool fullMeters = false)
    {
        var rules = fullMeters ? MatchRules.CombatLab : new MatchRules { PlayIntros = false };
        var match = new Match(new StageDefinition { P1StartX = p1X, P2StartX = p2X }, new Fighter(p1, 1, 1), new Fighter(p2, 2, 2), rules)
        {
            FullMeters = fullMeters
        };
        for (int i = 0; i < 600 && match.Phase != MatchPhase.Fighting; i++)
            match.Tick(FighterInput.None, FighterInput.None);
        Assert.Equal(MatchPhase.Fighting, match.Phase);
        return match;
    }

    // what happened while the match ran: the events, and the names of the moves each side started
    public sealed record Result(List<MatchEventKind> Events, List<string> P1Moves, List<string> P2Moves);

    public static Result Run(Match match, int ticks, Func<int, InputButtons>? p1 = null, Func<int, InputButtons>? p2 = null,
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
    public static Func<int, InputButtons> Inputs(params InputButtons[] inputs) =>
        i => i < inputs.Length ? inputs[i] : InputButtons.None;
}
