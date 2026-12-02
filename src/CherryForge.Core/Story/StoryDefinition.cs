using System.Text.Json;
using CherryForge.Core.Characters;

namespace CherryForge.Core.Story;

// One illustrated panel of a story scene. Image is a full path ("" = no picture, just the text over black).
// Speaker "" means narration.
public sealed record ScenePanel(string Image, string Speaker, string Text);

public abstract record StoryStep;

// panels shown one after another, Enter to move on
public sealed record SceneStep(IReadOnlyList<ScenePanel> Panels) : StoryStep;

// One fight, or a gauntlet when there's more than one opponent: they come one at a time,
// one round each, and the player's health carries over with TopUp added between them.
//   Arena       - arena folder name
//   BlockChance - how often the CPU blocks (0 to 1), so early fights can be easier
//   Palette     - opponent colours (2 = the alternative colours, for a captain or a rival)
public sealed record FightStep(string Arena, IReadOnlyList<string> Opponents, int Rounds, int TopUp,
    float BlockChance, string Title, int Palette) : StoryStep
{
    public bool IsGauntlet => Opponents.Count > 1;
}

// Fighter = who the player fights as in this chapter (a fighter folder name)
public sealed record StoryChapter(string Id, string Title, string Subtitle, string Fighter, IReadOnlyList<StoryStep> Steps);

// The Protocol - content/story/story.json. Chapters run in order; each is a list of scenes and fights.
public sealed record StoryDefinition(string Title, string Tagline, IReadOnlyList<StoryChapter> Chapters)
{
    public const string FileName = "story.json";

    public static StoryDefinition Load(string path)
    {
        var file = Directory.Exists(path) ? Path.Combine(path, FileName) : path;
        var folder = Path.GetDirectoryName(Path.GetFullPath(file))!;
        using var document = JsonDocument.Parse(File.ReadAllText(file),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var root = document.RootElement;

        var chapters = Json.Array(root, "chapters").Select(chapter => new StoryChapter(
            Json.Text(chapter, "id", ""),
            Json.Text(chapter, "title", ""),
            Json.Text(chapter, "subtitle", ""),
            Json.Text(chapter, "fighter", ""),
            Json.Array(chapter, "steps").Select(step => ReadStep(step, folder)).ToList())).ToList();

        return new StoryDefinition(Json.Text(root, "title", "THE PROTOCOL"), Json.Text(root, "tagline", ""), chapters);
    }

    private static StoryStep ReadStep(JsonElement step, string folder)
    {
        if (step.TryGetProperty("scene", out var scene))
        {
            return new SceneStep(scene.EnumerateArray().Select(panel =>
            {
                var image = Json.Text(panel, "image", "");
                return new ScenePanel(
                    image.Length > 0 ? Path.GetFullPath(Path.Combine(folder, image)) : "",
                    Json.Text(panel, "speaker", ""),
                    Json.Text(panel, "text", ""));
            }).ToList());
        }

        if (step.TryGetProperty("fight", out var fight))
        {
            // "opponent": "x" for one fight, "opponents": [...] for a gauntlet
            var opponents = Json.Array(fight, "opponents").Select(o => o.GetString() ?? "").ToList();
            if (opponents.Count == 0)
                opponents.Add(Json.Text(fight, "opponent", ""));

            return new FightStep(
                Json.Text(fight, "arena", ""),
                opponents,
                (int)Json.Float(fight, "rounds", 1),
                (int)Json.Float(fight, "topUp", 150),
                Json.Float(fight, "cpu", 0.45f),
                Json.Text(fight, "title", ""),
                (int)Json.Float(fight, "palette", 1));
        }

        throw new InvalidDataException("A story step needs a \"scene\" or a \"fight\".");
    }
}
