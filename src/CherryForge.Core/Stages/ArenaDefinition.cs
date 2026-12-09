using System.Text.Json;
using CherryForge.Core.Characters;

namespace CherryForge.Core.Stages;

// One hand-drawn image in an arena, drawn back to front in file order.
//   X, Y      - where its top-left corner sits, in the arena's drawing pixels, x measured from the middle
//   Parallax  - how much it moves with the camera: 0 = stays put (far away), 1 = moves with the floor,
//               above 1 = foreground passing in front
//   Front     - drawn over the fighters
//   Tile      - repeats left and right forever
//   ScrollX   - drifts sideways on its own, drawing pixels per tick (smoke, molten flow)
//   Additive  - glows instead of covering what's behind it
//   Pulse     - opacity breathes between PulseMin and PulseMax, PulseSpeed cycles per second
public sealed record ArenaLayer(
    string Image, float X, float Y, float Parallax, bool Front, bool Tile, float ScrollX,
    bool Additive, float PulseMin, float PulseMax, float PulseSpeed);

// An area that keeps throwing up particles, in drawing pixels. Rate = particles per second.
// Kind is what they are: "embers" (rise and cool, the default), "ash" (grey flakes drifting down),
// "rain" (fast slanted streaks), "sparks" (bright bursts that fall) or "dust" (slow pale motes).
public sealed record EmberSource(float Left, float Top, float Right, float Bottom, float Rate, bool Front, string Kind = "embers")
{
    public static readonly string[] Kinds = { "embers", "ash", "rain", "sparks", "dust" };
}

// A light in the arena that lights the fighters (the Heart, a furnace, the slag river below).
//   X, Y      - where it is in stage units: x from the middle of the stage, y from the floor (negative = up)
//   R, G, B   - its colour, 0-255
//   Strength  - how bright, roughly 0-1
//   Radius    - fades to nothing this far away, in stage units (0 = doesn't fade, like the sun)
//   Flicker   - 0 = steady, 1 = flickers right down to nothing
public sealed record ArenaLight(float X, float Y, byte R, byte G, byte B, float Strength, float Radius, float Flicker);

// A CherryForge arena: a folder with arena.json and hand-drawn PNG layers.
// Drawn for a 16:9 screen; everything in arena.json is in the arena's own drawing pixels
// ("size": [1704, 960] is 4x the 426x240 screen the fight runs in) and Scale turns it into stage units.
public sealed record ArenaDefinition(StageDefinition Stage, IReadOnlyList<ArenaLayer> Layers,
    IReadOnlyList<EmberSource> Embers, float Scale)
{
    // where it comes on the arena select (lowest first; ties go by folder name). The Forge Floor is 1.
    public int Order { get; init; } = 100;

    // the lights that light the fighters, and how much of the fighters' own colour shows without them (0-255 each)
    public IReadOnlyList<ArenaLight> Lights { get; init; } = Array.Empty<ArenaLight>();
    public (byte R, byte G, byte B) Ambient { get; init; } = (255, 255, 255);

    // built in 3D instead of (or as well as) flat layers - null for a flat arena
    public ArenaScene? Scene { get; init; }

    public const string FileName = "arena.json";

    // the fight's screen in stage units - 16:9 at the classic 240 height
    public const int ScreenWidth = 426;
    public const int ScreenHeight = 240;

    private static readonly JsonDocumentOptions Options = new()
    {
        CommentHandling = JsonCommentHandling.Skip,
        AllowTrailingCommas = true
    };

    public static ArenaDefinition Load(string path)
    {
        var file = Directory.Exists(path) ? Path.Combine(path, FileName) : path;
        var folder = Path.GetDirectoryName(Path.GetFullPath(file))!;
        using var document = JsonDocument.Parse(File.ReadAllText(file), Options);
        var root = document.RootElement;

        var size = Json.Floats(root, "size", 2, 0);
        float scale = size[0] > 0 ? ScreenWidth / size[0] : 1f;
        float S(float drawingPixels) => drawingPixels * scale;

        var bounds = Json.Floats(root, "bounds", 2, 0);
        var camera = Json.Floats(root, "camera", 2, 0);
        var start = Json.Floats(root, "start", 2, 0);
        var name = Json.Text(root, "name", Path.GetFileName(folder));

        var stage = new StageDefinition
        {
            DefPath = Path.GetFullPath(file),
            Name = name,
            DisplayName = name,
            Author = Json.Text(root, "author", ""),
            LocalWidth = ScreenWidth,
            LocalHeight = ScreenHeight,
            ZOffset = S(Json.Float(root, "floor", 880)),
            LeftBound = S(bounds[0]),
            RightBound = S(bounds[1]),
            CameraBoundLeft = S(camera[0]),
            CameraBoundRight = S(camera[1]),
            CameraBoundHigh = S(Json.Float(root, "cameraHigh", -100)),
            VerticalFollow = Json.Float(root, "verticalFollow", 0.2f),
            P1StartX = S(start[0]),
            P2StartX = S(start[1]),
            ScreenLeft = S(Json.Float(root, "screenEdge", 60)),
            ScreenRight = S(Json.Float(root, "screenEdge", 60)),
            ShadowIntensity = Json.Float(root, "shadow", 128),
            ShadowScaleY = Json.Float(root, "shadowScale", 0.4f)
        };

        var layers = Json.Array(root, "layers").Select(layer =>
        {
            var pulse = Json.Floats(layer, "pulse", 3, 0);
            return new ArenaLayer(
                Path.GetFullPath(Path.Combine(folder, Json.Text(layer, "image", ""))),
                Json.Float(layer, "x", 0),
                Json.Float(layer, "y", 0),
                Json.Float(layer, "parallax", 1),
                Json.Bool(layer, "front", false),
                Json.Bool(layer, "tile", false),
                Json.Float(layer, "scrollX", 0),
                Json.Text(layer, "blend", "").Equals("add", StringComparison.OrdinalIgnoreCase),
                // "pulse": [min, max, speed] - leave it out for a layer that's always fully there
                layer.TryGetProperty("pulse", out _) ? pulse[0] : 1,
                layer.TryGetProperty("pulse", out _) ? pulse[1] : 1,
                pulse[2]);
        }).ToList();

        var embers = Json.Array(root, "embers").Select(source =>
        {
            var area = Json.Floats(source, "area", 4, 0);
            var kind = Json.Text(source, "kind", "embers").ToLowerInvariant();
            return new EmberSource(area[0], area[1], area[2], area[3],
                Json.Float(source, "rate", 20), Json.Bool(source, "front", false),
                EmberSource.Kinds.Contains(kind) ? kind : "embers");
        }).ToList();

        // "lights": [ { "at": [x, y], "colour": [r, g, b], "strength": 0.6, "radius": 1600, "flicker": 0.2 } ]
        // in drawing pixels like everything else here, turned into stage units
        float zOffset = stage.ZOffset;
        var lights = Json.Array(root, "lights").Select(light =>
        {
            var at = Json.Floats(light, "at", 2, 0);
            var colour = Json.Floats(light, "colour", 3, 255);
            return new ArenaLight(S(at[0]), S(at[1]) - zOffset, Byte(colour[0]), Byte(colour[1]), Byte(colour[2]),
                Math.Max(0, Json.Float(light, "strength", 0.5f)), Math.Max(0, S(Json.Float(light, "radius", 0))),
                Math.Clamp(Json.Float(light, "flicker", 0), 0, 1));
        }).ToList();
        var ambient = Json.Floats(root, "ambient", 3, 255);

        return new ArenaDefinition(stage, layers, embers, scale)
        {
            Order = (int)Json.Float(root, "order", 100),
            Lights = lights,
            Ambient = (Byte(ambient[0]), Byte(ambient[1]), Byte(ambient[2])),
            Scene = root.TryGetProperty("scene", out var scene) && scene.ValueKind == JsonValueKind.Object
                ? ArenaScene.Parse(scene, folder, scale) : null
        };
    }

    private static byte Byte(float value) => (byte)Math.Clamp((int)MathF.Round(value), 0, 255);

    // Strength of a light at a tick, with its flicker - deterministic, so a replay looks the same.
    public static float Brightness(ArenaLight light, long tick, int index = 0)
    {
        if (light.Flicker <= 0)
            return light.Strength;
        // two sine waves at awkward speeds read as an uneven flicker rather than a pulse
        float wave = 0.5f + 0.25f * MathF.Sin(tick * 0.21f + index * 1.7f) + 0.25f * MathF.Sin(tick * 0.537f + index * 0.9f);
        return light.Strength * (1 - light.Flicker * wave);
    }
}
