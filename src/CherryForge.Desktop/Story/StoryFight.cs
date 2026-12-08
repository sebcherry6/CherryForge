using CherryForge.Core.Fight;

namespace CherryForge.Desktop.Story;

// What a fight screen needs to know when it's part of The Protocol rather than a Grudge Match:
// the story's rules for the match, how hard the CPU blocks, the title shown over the fight,
// and who to tell when it's over.
public sealed record StoryFight(MatchRules Rules, float BlockChance, string Title, Action<Match> Finished)
{
    // what the pause menu's quit says (the Survival Circuit uses these fights too)
    public string QuitLabel { get; init; } = "QUIT THE STORY";
}
