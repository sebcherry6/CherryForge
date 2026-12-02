using CherryForge.Core.Characters;

namespace CherryForge.Desktop.Screens;

// Who's fighting: chosen on the character select screen, carried through arena select into the fight.
// The same fighter on both sides gets P2's second colours, unless the story asks for particular ones.
public sealed record MatchSetup(GameMode Mode, Character P1, Character P2)
{
    public int? P2Colours { get; init; }

    public int P1Palette => 1;
    public int P2Palette => P2Colours ?? (P2 == P1 ? 2 : 1);
}
