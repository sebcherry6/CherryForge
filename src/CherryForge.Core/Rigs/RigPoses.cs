using System.Text.Json;

namespace CherryForge.Core.Rigs;

// The pose behind one sprite, and the limb it attacks with on that frame (f_fist, b_foot... or null).
public sealed record PosedSprite(RigPose Pose, string? Active);

// A fighter's art/fighters/<id>/poses.json: their body, and the pose behind every sprite. Written by the tools.
public sealed class RigPoses
{
    public const string FileName = "poses.json";

    public RigBody Body { get; }
    public IReadOnlyDictionary<string, PosedSprite> Sprites { get; }

    private RigPoses(RigBody body, IReadOnlyDictionary<string, PosedSprite> sprites)
    {
        Body = body;
        Sprites = sprites;
    }

    public static RigPoses Load(string path)
    {
        var file = Directory.Exists(path) ? Path.Combine(path, FileName) : path;
        using var document = JsonDocument.Parse(File.ReadAllText(file));
        var root = document.RootElement;

        var b = root.GetProperty("body");
        double D(string name) => b.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : 0;
        var width = b.TryGetProperty("width", out var w)
            ? w.EnumerateObject().ToDictionary(x => x.Name, x => x.Value.GetDouble())
            : new Dictionary<string, double>();
        var body = new RigBody(D("thigh"), D("shin"), D("torso"), D("neck"), D("head"), D("upper_arm"), D("forearm"), width, D("weapon"));

        var sprites = new Dictionary<string, PosedSprite>();
        foreach (var sprite in root.GetProperty("sprites").EnumerateObject())
        {
            var p = sprite.Value.GetProperty("pose");
            double A(string name) => p.TryGetProperty(name, out var v) ? v.GetDouble() : 0;
            var pose = new RigPose(A("t"), A("h"), A("fs"), A("fe"), A("bs"), A("be"), A("fh"), A("fk"), A("bh"), A("bk"), A("dx"));
            string? active = sprite.Value.TryGetProperty("active", out var a) && a.ValueKind == JsonValueKind.String ? a.GetString() : null;
            sprites[sprite.Name] = new PosedSprite(pose, active);
        }
        return new RigPoses(body, sprites);
    }
}
