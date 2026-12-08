using System.Text.Json;
using CherryForge.Core.Characters;
using CherryForge.Core.Story;

namespace CherryForge.Core.Survival;

// What one fighter gets in the Survival Circuit: who their rival is, where that fight happens ("" = the
// usual rotation), what's said before it, and the ending they see when they beat Crucible (EndingTitle is
// its name, on the title card and in the Endings gallery).
public sealed record SurvivalFighter(string Rival, IReadOnlyList<ScenePanel> RivalScene, IReadOnlyList<ScenePanel> Ending,
    string RivalArena = "", string EndingTitle = "");

// The Survival Circuit - content/survival/survival.json. The ladder is RandomFights opponents picked
// at random, then the player's rival, then their shadow (themselves in their other colours), then the boss.
//   Cpu    - how often the CPU blocks on each stage, so the climb gets harder (the last value carries on)
//   Arenas - arena folder names, used in turn
public sealed record SurvivalDefinition(
    string Title,
    int RandomFights,
    int Rounds,
    IReadOnlyList<string> Arenas,
    IReadOnlyList<float> Cpu,
    IReadOnlyList<ScenePanel> ShadowScene,
    string ShadowArena,
    string Boss,
    string BossArena,
    IReadOnlyList<ScenePanel> BossScene,
    IReadOnlyDictionary<string, SurvivalFighter> Fighters)
{
    public const string FileName = "survival.json";

    // plays for everyone once the boss goes down, before their own ending
    public IReadOnlyList<ScenePanel> BossDefeat { get; init; } = Array.Empty<ScenePanel>();

    // the ladder is always this long: the random fights, the rival, the shadow and the boss
    public int Stages => RandomFights + 3;

    public float BlockChanceFor(int stage) => Cpu.Count == 0 ? 0.45f : Cpu[Math.Min(stage, Cpu.Count - 1)];

    public static SurvivalDefinition Load(string path)
    {
        var file = Directory.Exists(path) ? Path.Combine(path, FileName) : path;
        var folder = Path.GetDirectoryName(Path.GetFullPath(file))!;
        using var document = JsonDocument.Parse(File.ReadAllText(file),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var root = document.RootElement;

        IReadOnlyList<ScenePanel> Panels(JsonElement parent, string name) =>
            Json.Array(parent, name).Select(panel =>
            {
                var image = Json.Text(panel, "image", "");
                return new ScenePanel(
                    image.Length > 0 ? Path.GetFullPath(Path.Combine(folder, image)) : "",
                    Json.Text(panel, "speaker", ""),
                    Json.Text(panel, "text", ""));
            }).ToList();

        var fighters = new Dictionary<string, SurvivalFighter>(StringComparer.OrdinalIgnoreCase);
        if (root.TryGetProperty("fighters", out var list) && list.ValueKind == JsonValueKind.Object)
        {
            foreach (var fighter in list.EnumerateObject())
                fighters[fighter.Name] = new SurvivalFighter(Json.Text(fighter.Value, "rival", ""),
                    Panels(fighter.Value, "rivalScene"), Panels(fighter.Value, "ending"), Json.Text(fighter.Value, "arena", ""),
                    Json.Text(fighter.Value, "endingTitle", ""));
        }

        var boss = root.TryGetProperty("boss", out var b) ? b : default;
        var shadow = root.TryGetProperty("shadow", out var s) ? s : default;
        return new SurvivalDefinition(
            Json.Text(root, "title", "SURVIVAL CIRCUIT"),
            Math.Max(0, (int)Json.Float(root, "randomFights", 5)),
            Math.Max(1, (int)Json.Float(root, "rounds", 2)),
            Json.Array(root, "arenas").Select(a => a.GetString() ?? "").Where(a => a.Length > 0).ToList(),
            Json.Array(root, "cpu").Select(c => c.GetSingle()).ToList(),
            shadow.ValueKind == JsonValueKind.Object ? Panels(shadow, "scene") : Array.Empty<ScenePanel>(),
            shadow.ValueKind == JsonValueKind.Object ? Json.Text(shadow, "arena", "") : "",
            boss.ValueKind == JsonValueKind.Object ? Json.Text(boss, "id", "crucible") : "crucible",
            boss.ValueKind == JsonValueKind.Object ? Json.Text(boss, "arena", "") : "",
            boss.ValueKind == JsonValueKind.Object ? Panels(boss, "scene") : Array.Empty<ScenePanel>(),
            fighters)
        {
            BossDefeat = boss.ValueKind == JsonValueKind.Object ? Panels(boss, "defeat") : Array.Empty<ScenePanel>()
        };
    }
}
