using System.Text.Json;

namespace CherryForge.Core.Rigs;

// One body part: its picture, the point that sits on the joint and (optionally) the point on the next joint.
// All in the part's own pixels. Shade = darkened when it's drawn on the far side of the body.
public sealed record RigPart(string Name, string File, double PivotX, double PivotY, double? TipX, double? TipY, bool Shade = true)
{
    public bool HasTip => TipX.HasValue && TipY.HasValue;
}

// A fighter's art/fighters/<id>/rig.json - which part goes on which bone. See docs/rig-format.md.
public sealed class RigDefinition
{
    public const string FileName = "rig.json";

    // back to front: b_ = the far side of the body, f_ = the near side (same list as tools/rig.py)
    public static readonly string[] Order =
    {
        "b_upper_arm", "b_forearm", "b_hand", "b_thigh", "b_shin", "b_foot",
        "torso", "pelvis", "head",
        "f_thigh", "f_shin", "f_foot",
        "f_upper_arm", "f_forearm", "weapon", "f_hand"
    };

    // the attacking limb in poses.json -> the slot that swaps to its impact part
    public static readonly IReadOnlyDictionary<string, string> ImpactSlots = new Dictionary<string, string>
    {
        ["f_fist"] = "f_hand", ["b_fist"] = "b_hand", ["f_foot"] = "f_foot", ["b_foot"] = "b_foot"
    };

    public string Folder { get; }
    public double PixelsPerUnit { get; }
    public double BackShade { get; }

    // 0 = light falls on the parts smoothly, otherwise in this many hard bands (cartoon style)
    public int LightBands { get; init; }
    public IReadOnlyDictionary<string, RigPart> Parts { get; }
    public IReadOnlyDictionary<string, string> Impact { get; }
    public IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> Swaps { get; }

    private RigDefinition(string folder, double ppu, double backShade, IReadOnlyDictionary<string, RigPart> parts,
        IReadOnlyDictionary<string, string> impact, IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> swaps)
    {
        Folder = folder;
        PixelsPerUnit = ppu;
        BackShade = backShade;
        Parts = parts;
        Impact = impact;
        Swaps = swaps;
    }

    public static RigDefinition Load(string path)
    {
        var file = Directory.Exists(path) ? Path.Combine(path, FileName) : path;
        var folder = Path.GetDirectoryName(Path.GetFullPath(file))!;
        using var document = JsonDocument.Parse(File.ReadAllText(file),
            new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var root = document.RootElement;

        var parts = new Dictionary<string, RigPart>();
        if (root.TryGetProperty("parts", out var partList))
        {
            foreach (var part in partList.EnumerateObject())
            {
                var pivot = part.Value.GetProperty("pivot");
                double? tipX = null, tipY = null;
                if (part.Value.TryGetProperty("tip", out var tip))
                {
                    tipX = tip[0].GetDouble();
                    tipY = tip[1].GetDouble();
                }
                bool shade = !part.Value.TryGetProperty("shade", out var s) || s.ValueKind != JsonValueKind.False;
                parts[part.Name] = new RigPart(part.Name, part.Value.GetProperty("file").GetString() ?? "",
                    pivot[0].GetDouble(), pivot[1].GetDouble(), tipX, tipY, shade);
            }
        }

        var impact = new Dictionary<string, string>();
        if (root.TryGetProperty("impact", out var impactList))
            foreach (var entry in impactList.EnumerateObject())
                impact[entry.Name] = entry.Value.GetString() ?? "";

        var swaps = new Dictionary<string, IReadOnlyDictionary<string, string>>();
        if (root.TryGetProperty("swaps", out var swapList))
        {
            foreach (var sprite in swapList.EnumerateObject())
            {
                swaps[sprite.Name] = sprite.Value.EnumerateObject().ToDictionary(
                    slot => slot.Name, slot => slot.Value.ValueKind == JsonValueKind.String ? slot.Value.GetString() ?? "" : "");
            }
        }

        return new RigDefinition(folder,
            root.TryGetProperty("pixelsPerUnit", out var ppu) ? ppu.GetDouble() : 4,
            root.TryGetProperty("backShade", out var back) ? back.GetDouble() : 0.62,
            parts, impact, swaps)
        {
            LightBands = root.TryGetProperty("lightBands", out var bands) && bands.ValueKind == JsonValueKind.Number
                ? Math.Clamp(bands.GetInt32(), 0, 16) : 0
        };
    }

    public string PathTo(RigPart part) => Path.Combine(Folder, part.File);

    // a whole hand-drawn frame for this sprite, if there is one (it replaces the rig completely)
    public string DrawnFramePath(string sprite) => Path.Combine(Folder, "frames", sprite + ".png");

    // The part drawn on a slot in this sprite: null = the rig has nothing for it, "" = deliberately hidden.
    // hitting = the slot landing an attack on this frame, if any.
    public string? PartFor(string slot, string? sprite = null, string? hitting = null)
    {
        if (sprite != null && Swaps.TryGetValue(sprite, out var swap) && swap.TryGetValue(slot, out var swapped))
            return swapped;
        if (slot == hitting)
        {
            if (Impact.TryGetValue(slot, out var exact))
                return exact;
            if (slot.Length > 2 && Impact.TryGetValue(slot[2..], out var both))
                return both;
        }
        if (Parts.ContainsKey(slot))
            return slot;
        if (slot.Length > 2 && (slot.StartsWith("f_") || slot.StartsWith("b_")) && Parts.ContainsKey(slot[2..]))
            return slot[2..];
        return null;
    }
}
