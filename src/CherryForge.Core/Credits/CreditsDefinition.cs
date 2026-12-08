using System.Text.Json;
using CherryForge.Core.Characters;

namespace CherryForge.Core.Credits;

public enum CreditKind { Title, Heading, Line, Gap }

public sealed record CreditLine(CreditKind Kind, string Text);

// One block of the credits. Cast = true fills the lines in from the roster (forge name and real name),
// so a new fighter turns up in the credits without anyone remembering to add them.
public sealed record CreditsSection(string Heading, IReadOnlyList<string> Lines, bool Cast);

// The credits that roll after a Survival Circuit ending, and from the Endings gallery - content/credits.json.
public sealed record CreditsDefinition(string Title, IReadOnlyList<CreditsSection> Sections, string Closing)
{
    public const string FileName = "credits.json";

    public static CreditsDefinition Load(string path)
    {
        var file = Directory.Exists(path) ? Path.Combine(path, FileName) : path;
        using var document = JsonDocument.Parse(File.ReadAllText(file),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var root = document.RootElement;

        var sections = Json.Array(root, "sections").Select(section => new CreditsSection(
            Json.Text(section, "heading", ""),
            Json.Array(section, "lines").Select(line => line.GetString() ?? "").ToList(),
            Json.Bool(section, "cast", false))).ToList();

        return new CreditsDefinition(Json.Text(root, "title", "CHERRYFORGE"), sections, Json.Text(root, "closing", ""));
    }

    // Everything that scrolls past, top to bottom. cast = (forge name, real name) for every fighter on the roster.
    public IReadOnlyList<CreditLine> Roll(IEnumerable<(string ForgeName, string RealName)> cast)
    {
        var roll = new List<CreditLine> { new(CreditKind.Title, Title), new(CreditKind.Gap, "") };
        var fighters = cast.ToList();

        foreach (var section in Sections)
        {
            if (section.Heading.Length > 0)
                roll.Add(new(CreditKind.Heading, section.Heading));
            foreach (var line in section.Lines)
                roll.Add(new(CreditKind.Line, line));
            if (section.Cast)
            {
                foreach (var (forgeName, realName) in fighters)
                    roll.Add(new(CreditKind.Line, realName.Length > 0 ? $"{forgeName}  -  {realName}" : forgeName));
            }
            roll.Add(new(CreditKind.Gap, ""));
        }

        if (Closing.Length > 0)
            roll.Add(new(CreditKind.Title, Closing));
        return roll;
    }
}
