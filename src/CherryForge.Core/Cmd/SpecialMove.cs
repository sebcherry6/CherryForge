namespace CherryForge.Core.Cmd;

// A move from the CMD's [Statedef -1] block: "go to state StateNumber when one of these commands
// is entered". Listed in file order, which is also priority order - supers come before specials.
public sealed record SpecialMove(
    int StateNumber,
    string CommandName,
    IReadOnlyList<CommandDefinition> Commands,
    int RequiredPower,
    bool InAir)
{
    // a Meltdown: only works in the few seconds after the winning KO ("STRIKE WHILE IT'S HOT")
    public bool IsMeltdown { get; init; }
}
