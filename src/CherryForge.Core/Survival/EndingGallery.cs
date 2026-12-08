using CherryForge.Core.Story;

namespace CherryForge.Core.Survival;

// One fighter's ending as the Endings gallery shows it. Locked until they've cleared the Survival Circuit.
public sealed record EndingEntry(string Fighter, string Title, IReadOnlyList<ScenePanel> Panels, bool Unlocked)
{
    // the picture on the gallery card: the last one in the ending, which is where they end up
    public string Picture => Panels.LastOrDefault(p => p.Image.Length > 0)?.Image ?? "";
}

// The Endings gallery: one card per fighter on the roster who has an ending, in roster order.
public static class EndingGallery
{
    public static IReadOnlyList<EndingEntry> Build(SurvivalDefinition definition, IEnumerable<string> roster,
        IEnumerable<string> cleared)
    {
        var done = new HashSet<string>(cleared, StringComparer.OrdinalIgnoreCase);
        return roster
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .Where(id => definition.Fighters.TryGetValue(id, out var f) && f.Ending.Count > 0)
            .Select(id =>
            {
                var fighter = definition.Fighters[id];
                var title = fighter.EndingTitle.Length > 0 ? fighter.EndingTitle : id.ToUpperInvariant();
                return new EndingEntry(id, title, fighter.Ending, done.Contains(id));
            })
            .ToList();
    }
}
