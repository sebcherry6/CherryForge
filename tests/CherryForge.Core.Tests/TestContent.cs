using CherryForge.Core.Characters;

namespace CherryForge.Core.Tests;

// The content folder gets copied next to the test dll on build (see the .csproj).
internal static class TestContent
{
    public static string PathTo(params string[] parts) =>
        Path.Combine(new[] { AppContext.BaseDirectory, "content" }.Concat(parts).ToArray());

    public static readonly Lazy<Character> Temper = new(() => Character.Load(PathTo("fighters", "temper", "fighter.json")));
    public static readonly Lazy<Character> Grind = new(() => Character.Load(PathTo("fighters", "grind", "fighter.json")));
    public static readonly Lazy<Character> Arc = new(() => Character.Load(PathTo("fighters", "arc", "fighter.json")));
    public static readonly Lazy<Character> Kiln = new(() => Character.Load(PathTo("fighters", "kiln", "fighter.json")));
    public static readonly Lazy<Character> Enforcer = new(() => Character.Load(PathTo("fighters", "cindrex-enforcer", "fighter.json")));

    // A tiny fighter written by hand into a temp folder (folder name = its id). No profile, one move.
    public static Character HandWrittenFighter(string id = "test-fighter")
    {
        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-" + Guid.NewGuid().ToString("N"), id);
        Directory.CreateDirectory(folder);
        File.WriteAllText(Path.Combine(folder, "fighter.json"), """
            {
              "name": "Test Fighter",
              "sprites": [ { "name": "idle-1", "file": "sprites/idle-1.png", "axis": [20, 90] } ],
              "animations": {
                "stand": { "frames": [ { "sprite": "idle-1", "ticks": 8, "hurt": [[-15, -85, 15, 0]] } ] }
              },
              "moves": {},
              "specials": []
            }
            """);
        return Character.Load(Path.Combine(folder, "fighter.json"));
    }
}
