namespace CherryForge.Core.Characters;

// Who a fighter is, for the character select screen and the story.
// Portrait is a full path to an image, or "" to use the fighter's standing frame instead.
public sealed record FighterProfile(string ForgeName, string RealName, string Style, string Bio, string Portrait = "")
{
    // a fighter with no profile (MUGEN characters) just shows its name
    public static FighterProfile From(string displayName) => new(displayName.ToUpperInvariant(), "", "", "");
}
