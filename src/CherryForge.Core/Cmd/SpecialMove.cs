namespace CherryForge.Core.Cmd;

// A special move from fighter.json's "specials": "start move StateNumber when one of these commands
// is entered". Listed in file order, which is also priority order - Heartfires before Forge Arts,
// enhanced versions before the plain ones.
public sealed record SpecialMove(
    int StateNumber,
    string CommandName,
    IReadOnlyList<CommandDefinition> Commands,
    int RequiredPower,
    bool InAir)
{
    // a Meltdown: only works in the few seconds after the winning KO ("STRIKE WHILE IT'S HOT")
    public bool IsMeltdown { get; init; }

    // an enhanced (EX) version of a special: the same motion with two buttons, for a bar of meter
    public bool IsEnhanced { get; init; }

    // ki it costs (1000 = one bar of the ki bar) - blasts and beams
    public int RequiredKi { get; init; }

    // a line about the move for the move list ("Armoured - walks through one hit")
    public string Note { get; init; } = "";

    // the direction its motion ends on, relative to facing (6 = forward, 4 = back, 2 = down) -
    // simple inputs use it: Forge + that direction does the move
    public int FinalDirection =>
        Commands.Where(c => c.HasMotion)
            .Select(c => c.Steps.Where(s => s.Direction != 0).Select(s => s.Direction).LastOrDefault())
            .FirstOrDefault();
}
