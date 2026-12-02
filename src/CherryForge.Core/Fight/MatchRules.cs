namespace CherryForge.Core.Fight;

// How a match is played. The default is a normal versus match; story fights change it -
// a gauntlet is a run of one-round matches with your health carried from one to the next.
public sealed record MatchRules
{
    public static readonly MatchRules Versus = new();

    public int RoundsToWin { get; init; } = Match.RoundsToWin;

    // P1's life at the start of the first round (null = full) - the health carried through a gauntlet
    public int? P1StartLife { get; init; }

    public bool PlayIntros { get; init; } = true;

    // whether the winner gets their Meltdown window
    public bool AllowMeltdown { get; init; } = true;

    // the Combat Lab: no clock, nobody can lose, and health refills once things calm down
    public bool Training { get; init; }

    public static readonly MatchRules CombatLab = new() { Training = true, PlayIntros = false, AllowMeltdown = false, RoundsToWin = 1 };
}
