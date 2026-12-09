using System.Text.Json;

namespace CherryForge.Core.Rigs;

// The sprites where an attack actually lands: frames with a hit box, in an animation that a move with hits uses.
// Intros and win poses have boxes too but no move, so their fists don't glow. Same rule as tools/rig.py.
public static class RigImpacts
{
    public static IReadOnlySet<string> From(string fighterJson)
    {
        using var document = JsonDocument.Parse(File.ReadAllText(fighterJson),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var root = document.RootElement;

        var attacking = new HashSet<string>();
        if (root.TryGetProperty("moves", out var moves))
        {
            foreach (var move in moves.EnumerateObject())
            {
                if (move.Value.TryGetProperty("hits", out var hits) && hits.ValueKind == JsonValueKind.Array && hits.GetArrayLength() > 0
                    && move.Value.TryGetProperty("animation", out var animation) && animation.GetString() is { } name)
                    attacking.Add(name);
            }
        }

        var sprites = new HashSet<string>();
        if (root.TryGetProperty("animations", out var animations))
        {
            foreach (var animation in animations.EnumerateObject())
            {
                if (!attacking.Contains(animation.Name) || !animation.Value.TryGetProperty("frames", out var frames))
                    continue;
                foreach (var frame in frames.EnumerateArray())
                {
                    if (frame.TryGetProperty("hit", out var hit) && hit.ValueKind == JsonValueKind.Array && hit.GetArrayLength() > 0
                        && frame.TryGetProperty("sprite", out var sprite) && sprite.GetString() is { } spriteName)
                        sprites.Add(spriteName);
                }
            }
        }
        return sprites;
    }
}
