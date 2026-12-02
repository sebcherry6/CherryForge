using System.Text.Json;

namespace CherryForge.Core.Characters;

// One square on the character select grid. Character is null for a fighter that's planned
// but not made yet - the grid shows it locked, so you can see the whole launch roster.
public sealed record RosterEntry(string Id, string Name, string Style, Character? Character)
{
    public bool IsLocked => Character == null;
}

// content/roster.json: the launch roster in select-screen order.
//   { "launch": [ { "id": "temper", "name": "TEMPER", "style": "Balanced martial arts" }, ... ] }
// Ids match fighter folder names, so content/fighters/temper fills the "temper" slot.
public static class Roster
{
    // includeNpcs: the Combat Lab lets you practise as (and against) the story-only fighters too
    public static IReadOnlyList<RosterEntry> Arrange(string? rosterFile, IEnumerable<Character> characters, bool includeNpcs = false)
    {
        // story-only fighters stay off the grid everywhere else
        var available = characters.Where(c => includeNpcs || !c.Profile.Npc).ToList();
        var entries = new List<RosterEntry>();

        if (rosterFile != null && File.Exists(rosterFile))
        {
            using var document = JsonDocument.Parse(File.ReadAllText(rosterFile),
                new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });

            foreach (var slot in Json.Array(document.RootElement, "launch"))
            {
                var id = Json.Text(slot, "id", "");
                var match = available.FirstOrDefault(c => c.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
                if (match != null)
                    available.Remove(match);

                entries.Add(new RosterEntry(id,
                    match?.Profile.ForgeName ?? Json.Text(slot, "name", id.ToUpperInvariant()),
                    match?.Profile.Style ?? Json.Text(slot, "style", ""),
                    match));
            }
        }

        // anything else (fighters not on the launch roster, story-only fighters in the Combat Lab) goes on the end
        entries.AddRange(available.Select(c => new RosterEntry(c.Id, c.Profile.ForgeName, c.Profile.Style, c)));
        return entries;
    }
}
