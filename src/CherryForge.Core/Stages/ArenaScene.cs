using System.Text.Json;
using CherryForge.Core.Characters;

namespace CherryForge.Core.Stages;

// What a 3D shape is covered in. Texture is a PNG or a .recipe.json (full path, "" = plain colour);
// Tile = how many stage units one copy of the texture covers; Emissive glows without any light on it;
// Pulse makes the glow breathe (0 = steady, 1 = right down to nothing); Scroll slides the texture along,
// in copies of it per second (flowing lava, rain on glass, a scrolling sign).
public sealed record SceneMaterial(string Name, string Texture, (float R, float G, float B) Tint,
    (float R, float G, float B) Emissive, float Tile, float Pulse)
{
    public (float U, float V) Scroll { get; init; }
}

public enum SceneShapeKind { Box, Cylinder, Plane, Diamond }

// One 3D shape, in stage units: x from the middle of the stage, y UP from the floor, z towards the camera
// (the fight happens at z = 0, so anything behind it has a negative z).
//   Box      - X, Y, Z = middle of its bottom face; SizeX/SizeY/SizeZ = width, height, depth
//   Cylinder - Axis "y": X, Z = middle, Y = bottom, SizeX = radius, SizeY = height.
//              Axis "x" or "z": lies along that axis, X/Y/Z = its middle, SizeY = length
//   Plane    - flat and level at height Y, middle at X, Z; SizeX = width, SizeZ = depth
//   Diamond  - an eight-sided gem (the Heart); X, Y, Z = its middle, SizeX = how far each point reaches
// Rotation turns it round the upright axis, in degrees.
public sealed record SceneShape(SceneShapeKind Kind, float X, float Y, float Z, float SizeX, float SizeY, float SizeZ,
    string Material, float Rotation = 0, int Sides = 12, char Axis = 'y')
{
    // Moving parts:
    //   Spin     - turns round the upright line through it, degrees a second (fans, radar, the Heart)
    //   Swing    - rocks from its top like a pendulum, side to side: up to Swing degrees, one swing every SwingTime seconds
    //   Bob      - rises and falls by Bob stage units every BobTime seconds (a crowd, something floating)
    //   Phase    - seconds to start late by, so a row of the same thing doesn't move in step
    //   HangFrom - the height it swings from, when that isn't its own top (a lamp on the end of a cable
    //              swings from where the cable is fixed, so the two move together)
    public float Spin { get; init; }
    public float Swing { get; init; }
    public float SwingTime { get; init; } = 3;
    public float Bob { get; init; }
    public float BobTime { get; init; } = 2;
    public float Phase { get; init; }
    public float? HangFrom { get; init; }

    public bool Moves => Spin != 0 || Swing != 0 || Bob != 0;

    // the top of the shape - what a swinging shape hangs from
    public float Top => HangFrom ?? Kind switch
    {
        SceneShapeKind.Cylinder when Axis != 'y' => Y + SizeX,
        SceneShapeKind.Diamond => Y + SizeY,
        _ => Y + SizeY
    };

    // How the shape is moved at a moment in time, as (turn in degrees round the upright, swing in degrees,
    // rise in stage units). Pure maths, so it's the same on every machine and easy to test.
    public (float Spin, float Swing, float Rise) Motion(float seconds)
    {
        float t = seconds + Phase;
        float swing = Swing == 0 ? 0 : Swing * MathF.Sin(t * MathF.Tau / Math.Max(0.1f, SwingTime));
        float rise = Bob == 0 ? 0 : Bob * MathF.Sin(t * MathF.Tau / Math.Max(0.1f, BobTime));
        return (Spin * t, swing, rise);
    }
}

// An arena built in 3D: shapes with materials, seen through a perspective camera that follows the fight.
// The camera is set up so the fight plane (z = 0) lines up exactly with a flat arena's floor and screen,
// so fighters, hitboxes and the 2D layers all still fit. Distance = how far back the camera sits: closer
// means stronger perspective. Lift = how far above that it really is - it still looks straight ahead, with
// its lens shifted down, so the fight plane stays put but you see down onto the floor behind it.
// Fog fades things into FogColour between FogStart and FogEnd from the camera.
public sealed record ArenaScene(float CameraDistance, float CameraLift, (byte R, byte G, byte B) FogColour, float FogStart, float FogEnd,
    (byte R, byte G, byte B) Background, IReadOnlyDictionary<string, SceneMaterial> Materials, IReadOnlyList<SceneShape> Shapes)
{
    // "scene" in arena.json. Positions and sizes are in drawing pixels like the rest of the file
    // (except y goes up from the floor here) and come out in stage units.
    public static ArenaScene Parse(JsonElement scene, string folder, float scale)
    {
        float S(float drawingPixels) => drawingPixels * scale;

        var materials = new Dictionary<string, SceneMaterial>(StringComparer.OrdinalIgnoreCase);
        if (scene.TryGetProperty("materials", out var list))
        {
            foreach (var m in list.EnumerateObject())
            {
                var texture = Json.Text(m.Value, "texture", "");
                var tint = Json.Floats(m.Value, "tint", 3, 255);
                var emissive = Json.Floats(m.Value, "emissive", 3, 0);
                var scroll = Json.Floats(m.Value, "scroll", 2, 0);
                materials[m.Name] = new SceneMaterial(m.Name,
                    texture.Length > 0 ? Path.GetFullPath(Path.Combine(folder, texture)) : "",
                    (tint[0] / 255f, tint[1] / 255f, tint[2] / 255f),
                    (emissive[0] / 255f, emissive[1] / 255f, emissive[2] / 255f),
                    Math.Max(1, S(Json.Float(m.Value, "tile", 256))),
                    Math.Clamp(Json.Float(m.Value, "pulse", 0), 0, 1))
                {
                    Scroll = (scroll[0], scroll[1])
                };
            }
        }

        var shapes = new List<SceneShape>();
        foreach (var shape in Json.Array(scene, "shapes"))
        {
            var swing = Json.Floats(shape, "swing", 2, 0);
            var bob = Json.Floats(shape, "bob", 2, 0);
            SceneShape Moving(SceneShape s) => s with
            {
                // the Heart turns slowly unless it's told otherwise
                Spin = shape.TryGetProperty("spin", out _) ? Json.Float(shape, "spin", 0) : s.Kind == SceneShapeKind.Diamond ? 40 : 0,
                Swing = swing[0], SwingTime = swing[1] > 0 ? swing[1] : 3,
                Bob = S(bob[0]), BobTime = bob[1] > 0 ? bob[1] : 2,
                Phase = Json.Float(shape, "phase", 0),
                HangFrom = shape.TryGetProperty("from", out _) ? S(Json.Float(shape, "from", 0)) : null
            };
            var material = Json.Text(shape, "material", "");
            if (!materials.ContainsKey(material))
                throw new InvalidDataException($"A shape uses the material \"{material}\", which the scene doesn't have.");
            float rotation = Json.Float(shape, "rotate", 0);

            if (shape.TryGetProperty("box", out _))
            {
                var b = Json.Floats(shape, "box", 6, 0);
                shapes.Add(Moving(new SceneShape(SceneShapeKind.Box, S(b[0]), S(b[1]), S(b[2]), S(b[3]), S(b[4]), S(b[5]), material, rotation)));
            }
            else if (shape.TryGetProperty("cylinder", out _))
            {
                var c = Json.Floats(shape, "cylinder", 5, 0);
                var axis = Json.Text(shape, "axis", "y").ToLowerInvariant();
                shapes.Add(Moving(new SceneShape(SceneShapeKind.Cylinder, S(c[0]), S(c[1]), S(c[2]), S(c[3]), S(c[4]), S(c[3]), material,
                    rotation, Math.Clamp((int)Json.Float(shape, "sides", 12), 3, 64), axis.Length > 0 && "xyz".Contains(axis[0]) ? axis[0] : 'y')));
            }
            else if (shape.TryGetProperty("plane", out _))
            {
                var p = Json.Floats(shape, "plane", 5, 0);
                shapes.Add(Moving(new SceneShape(SceneShapeKind.Plane, S(p[0]), S(p[1]), S(p[2]), S(p[3]), 0, S(p[4]), material, rotation)));
            }
            else if (shape.TryGetProperty("diamond", out _))
            {
                var d = Json.Floats(shape, "diamond", 4, 0);
                shapes.Add(Moving(new SceneShape(SceneShapeKind.Diamond, S(d[0]), S(d[1]), S(d[2]), S(d[3]), S(d[3]) * 1.5f, S(d[3]), material, rotation)));
            }
            else
            {
                throw new InvalidDataException("A scene shape needs one of \"box\", \"cylinder\", \"plane\" or \"diamond\".");
            }
        }

        var fog = Json.Floats(scene, "fog", 3, 0);
        var fogRange = Json.Floats(scene, "fogRange", 2, 0);
        var background = Json.Floats(scene, "background", 3, 0);
        return new ArenaScene(
            Math.Max(50, S(Json.Float(scene, "cameraDistance", 1600))),
            Math.Max(0, S(Json.Float(scene, "cameraLift", 0))),
            (Byte(fog[0]), Byte(fog[1]), Byte(fog[2])),
            S(fogRange[0] > 0 ? fogRange[0] : 1600), S(fogRange[1] > 0 ? fogRange[1] : 8000),
            (Byte(background[0]), Byte(background[1]), Byte(background[2])),
            materials, shapes);
    }

    // The camera for a fight camera position, in stage units: X, the height in the middle of the screen at the
    // fight plane (Height), where the camera really is (Eye, = Height + Lift) and how far back (Distance).
    // cameraX/cameraY are the 2D camera; zOffset is the floor's screen height.
    public (float X, float Height, float Eye, float Distance) Camera(float cameraX, float cameraY, float zOffset)
    {
        // the middle of the screen is ScreenHeight/2 down from the top; the floor is zOffset down -
        // so this height in the middle puts the floor exactly where a flat arena has it
        float height = zOffset - cameraY - ArenaDefinition.ScreenHeight / 2f;
        return (cameraX, height, height + CameraLift, CameraDistance);
    }

    // Where a point (stage units, y up) lands on the 426x240 screen - the same sums as the camera in the game.
    // Null when it's behind the camera.
    public (float X, float Y)? Project(float x, float y, float z, float cameraX, float cameraY, float zOffset)
    {
        var camera = Camera(cameraX, cameraY, zOffset);
        float depth = camera.Distance - z;
        if (depth <= 1)
            return null;
        float k = camera.Distance / depth;
        float sx = ArenaDefinition.ScreenWidth / 2f + (x - camera.X) * k;
        float sy = ArenaDefinition.ScreenHeight / 2f - ((y - camera.Eye) * k + (camera.Eye - camera.Height));
        return (sx, sy);
    }

    private static byte Byte(float v) => (byte)Math.Clamp((int)MathF.Round(v), 0, 255);
}
