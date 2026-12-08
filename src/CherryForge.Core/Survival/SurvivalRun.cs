using CherryForge.Core.Fight;
using CherryForge.Core.Story;

namespace CherryForge.Core.Survival;

public enum SurvivalStageKind
{
    Fight,   // someone off the roster, picked at random
    Rival,   // the player's rival, in their other colours
    Shadow,  // the player's own fighter, in their other colours
    Boss     // Crucible
}

// One rung of the ladder. Number counts from 1. Scene is what's shown before the fight (empty = none).
public sealed record SurvivalStage(int Number, SurvivalStageKind Kind, string Opponent, string Arena, float BlockChance,
    int Palette, string Title, IReadOnlyList<ScenePanel> Scene);

// a line of the score after a win ("LIFE LEFT  1,240")
public sealed record ScoreLine(string Label, int Points);

// One climb of the Survival Circuit: the ladder, how far up it the player is, their score and how many
// times they've continued. The Desktop plays the fights; this decides who's next and what a win is worth.
public sealed class SurvivalRun
{
    public const int StagePoints = 1000;
    public const int StraightRoundsBonus = 2000;
    public const int PerfectBonus = 5000;
    public const int MeltdownBonus = 3000;
    public const int BossBonus = 10000;

    private readonly SurvivalDefinition _definition;

    private SurvivalRun(SurvivalDefinition definition, string player, IReadOnlyList<SurvivalStage> ladder)
    {
        _definition = definition;
        Player = player;
        Ladder = ladder;
    }

    public string Player { get; }
    public IReadOnlyList<SurvivalStage> Ladder { get; }
    public int StageIndex { get; private set; }
    public int Score { get; private set; }
    public int Continues { get; private set; }

    public bool IsFinished => StageIndex >= Ladder.Count;
    public SurvivalStage Current => Ladder[Math.Min(StageIndex, Ladder.Count - 1)];
    public int StagesCleared => StageIndex;

    // every fight is the full thing: intros, best of three (by default) and a Meltdown if you earn one
    public MatchRules Rules => new() { RoundsToWin = _definition.Rounds, PlayIntros = true, AllowMeltdown = true };

    // what the player sees after beating Crucible (nothing if the file hasn't got an ending for them)
    public IReadOnlyList<ScenePanel> Ending =>
        _definition.Fighters.TryGetValue(Player, out var fighter) ? fighter.Ending : Array.Empty<ScenePanel>();

    // the ending's name for its title card ("" if it hasn't got one)
    public string EndingTitle =>
        _definition.Fighters.TryGetValue(Player, out var fighter) ? fighter.EndingTitle : "";

    // the scene everyone gets when Crucible goes down, before their own ending
    public IReadOnlyList<ScenePanel> BossDefeat => _definition.BossDefeat;

    // Builds the ladder for this fighter. roster = the ids that can be picked at random (the launch
    // roster); seed makes the order - the same seed always gives the same ladder.
    public static SurvivalRun Start(SurvivalDefinition definition, string player, IReadOnlyList<string> roster, int seed)
    {
        var random = new Random(seed);
        definition.Fighters.TryGetValue(player, out var own);
        var rival = own?.Rival is { Length: > 0 } r && !r.Equals(player, StringComparison.OrdinalIgnoreCase) ? r : null;

        // everyone except you and your rival, shuffled
        var pool = roster
            .Where(id => !id.Equals(player, StringComparison.OrdinalIgnoreCase)
                         && (rival == null || !id.Equals(rival, StringComparison.OrdinalIgnoreCase)))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        for (int i = pool.Count - 1; i > 0; i--)
        {
            int j = random.Next(i + 1);
            (pool[i], pool[j]) = (pool[j], pool[i]);
        }

        var ladder = new List<SurvivalStage>();
        string ArenaFor(int stage) => definition.Arenas.Count == 0 ? "" : definition.Arenas[stage % definition.Arenas.Count];
        void Add(SurvivalStageKind kind, string opponent, int palette, string title, IReadOnlyList<ScenePanel> scene, string? arena = null)
        {
            int index = ladder.Count;
            ladder.Add(new SurvivalStage(index + 1, kind, opponent, arena ?? ArenaFor(index), definition.BlockChanceFor(index),
                palette, title, scene));
        }

        foreach (var opponent in pool.Take(definition.RandomFights))
            Add(SurvivalStageKind.Fight, opponent, 1, "", Array.Empty<ScenePanel>());
        if (rival != null)
            Add(SurvivalStageKind.Rival, rival, 2, "RIVAL", own!.RivalScene, own.RivalArena.Length > 0 ? own.RivalArena : null);
        Add(SurvivalStageKind.Shadow, player, 2, "SHADOW", definition.ShadowScene,
            definition.ShadowArena.Length > 0 ? definition.ShadowArena : null);
        Add(SurvivalStageKind.Boss, definition.Boss, 1, "FINAL", definition.BossScene,
            definition.BossArena.Length > 0 ? definition.BossArena : null);

        return new SurvivalRun(definition, player, ladder);
    }

    // The player (P1) won this match. Adds up what it was worth, moves up a rung and returns the lines.
    public IReadOnlyList<ScoreLine> Won(Match match)
    {
        var stage = Current;
        var lines = new List<ScoreLine>
        {
            new($"STAGE {stage.Number} CLEAR", StagePoints * stage.Number),
            new("LIFE LEFT", match.P1.Life * 2),
            new("TIME LEFT", match.TimeLeft * 20)
        };
        if (match.P2Wins == 0)
            lines.Add(new("STRAIGHT ROUNDS", StraightRoundsBonus));
        if (match.P1.Life >= match.P1.MaxLife)
            lines.Add(new("PERFECT", PerfectBonus));
        if (match.FinishEffect != null)
            lines.Add(new("MELTDOWN", MeltdownBonus));
        if (stage.Kind == SurvivalStageKind.Boss)
            lines.Add(new("CRUCIBLE DOWN", BossBonus));

        Score += lines.Sum(l => l.Points);
        StageIndex++;
        return lines;
    }

    // Lost, and going again from the same rung - it costs half the score.
    public void Continue()
    {
        Continues++;
        Score /= 2;
    }
}
