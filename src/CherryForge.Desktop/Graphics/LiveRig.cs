using CherryForge.Core.Characters;
using CherryForge.Core.Rigs;
using CherryForge.Core.Stages;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// A fighter's rig loaded for drawing live: their parts as textures, a set of light maps for every part,
// and the pose behind every sprite. Anything it can't do (a missing pose, a hand-drawn frame, gore off)
// falls back to the baked sprite.
public sealed class LiveRig : IDisposable
{
    public RigDefinition Definition { get; }
    public RigPoses Poses { get; }
    public IReadOnlySet<string> Impacts { get; }

    private readonly Dictionary<string, Texture2D> _parts;
    private readonly Dictionary<string, Texture2D[]> _lightMaps;
    private readonly HashSet<string> _drawnFrames;

    private LiveRig(RigDefinition definition, RigPoses poses, IReadOnlySet<string> impacts,
        Dictionary<string, Texture2D> parts, Dictionary<string, Texture2D[]> lightMaps, HashSet<string> drawnFrames)
    {
        Definition = definition;
        Poses = poses;
        Impacts = impacts;
        _parts = parts;
        _lightMaps = lightMaps;
        _drawnFrames = drawnFrames;
    }

    // null if the fighter has no rig, or it's broken - they just use their baked sprites
    public static LiveRig? TryLoad(GraphicsDevice device, string rigFolder, string fighterJson)
    {
        try
        {
            if (!File.Exists(Path.Combine(rigFolder, RigDefinition.FileName)) || !File.Exists(Path.Combine(rigFolder, RigPoses.FileName)))
                return null;

            var definition = RigDefinition.Load(rigFolder);
            var poses = RigPoses.Load(rigFolder);
            var impacts = File.Exists(fighterJson) ? RigImpacts.From(fighterJson) : new HashSet<string>();

            var parts = new Dictionary<string, Texture2D>();
            var lightMaps = new Dictionary<string, Texture2D[]>();
            foreach (var part in definition.Parts.Values)
            {
                var texture = TextureLoader.LoadPng(device, definition.PathTo(part));
                parts[part.Name] = texture;
                lightMaps[part.Name] = BuildLightMaps(device, texture, definition.LightBands);
            }

            var framesFolder = Path.Combine(rigFolder, "frames");
            var drawn = Directory.Exists(framesFolder)
                ? Directory.GetFiles(framesFolder, "*.png").Select(f => Path.GetFileNameWithoutExtension(f)).ToHashSet()
                : new HashSet<string>();

            return new LiveRig(definition, poses, impacts, parts, lightMaps, drawn);
        }
        catch (Exception e) when (e is IOException or InvalidOperationException or ArgumentException
                                      or System.Text.Json.JsonException or KeyNotFoundException)
        {
            return null;
        }
    }

    // a sprite the rig can draw: it has a pose and nobody's drawn that frame by hand
    public bool CanDraw(string sprite) => Poses.Sprites.ContainsKey(sprite) && !_drawnFrames.Contains(sprite);

    public Texture2D Part(string name) => _parts[name];

    public Texture2D[] LightMaps(string name) => _lightMaps[name];

    // white, with how much light each pixel catches in its alpha - drawn additively in the light's colour
    private static Texture2D[] BuildLightMaps(GraphicsDevice device, Texture2D part, int bands)
    {
        var pixels = new Color[part.Width * part.Height];
        part.GetData(pixels);
        var alpha = pixels.Select(p => p.A).ToArray();

        return PartShading.Build(alpha, part.Width, part.Height, bands).Select(map =>
        {
            var texture = new Texture2D(device, part.Width, part.Height);
            texture.SetData(map.Select(a => new Color((byte)255, (byte)255, (byte)255, a)).ToArray());
            return texture;
        }).ToArray();
    }

    public void Dispose()
    {
        foreach (var texture in _parts.Values)
            texture.Dispose();
        foreach (var maps in _lightMaps.Values)
            foreach (var texture in maps)
                texture.Dispose();
    }
}

// Every fighter's live rig, loaded the first time they're drawn (light maps take a moment to work out).
public sealed class RigLibrary : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly string _artRoot;
    private readonly string _fightersRoot;
    private readonly Dictionary<string, LiveRig?> _rigs = new(StringComparer.OrdinalIgnoreCase);

    // artRoot = art/fighters, fightersRoot = content/fighters
    public RigLibrary(GraphicsDevice device, string artRoot, string fightersRoot)
    {
        _device = device;
        _artRoot = artRoot;
        _fightersRoot = fightersRoot;
    }

    public LiveRig? For(Character character)
    {
        if (character.Sprites is not ImageSpriteSet || string.IsNullOrEmpty(character.Id))
            return null;
        if (!_rigs.TryGetValue(character.Id, out var rig))
        {
            var fighterJson = Path.Combine(_fightersRoot, character.Id, "fighter.json");
            rig = LiveRig.TryLoad(_device, Path.Combine(_artRoot, character.Id), fighterJson);
            _rigs[character.Id] = rig;
        }
        return rig;
    }

    public void Dispose()
    {
        foreach (var rig in _rigs.Values)
            rig?.Dispose();
        _rigs.Clear();
    }
}

// Draws one frame of a fighter from their rig into a 600x600 target, lit by the arena's lights.
// The part's own colours are multiplied by the arena's ambient colour, then each light is added on top
// using the part's light maps - turned with the part, and mirrored when the fighter faces left.
public sealed class RigComposer
{
    private const int Size = RigLayout.FrameSize;

    // how high the light is aimed on the fighter's body, in stage units above their feet
    private const float ChestHeight = 55f;

    // adds the light's colour but leaves the frame's alpha alone, so the edges of a part don't get brighter than they are solid
    private static readonly BlendState LightBlend = new()
    {
        ColorSourceBlend = Blend.SourceAlpha,
        ColorDestinationBlend = Blend.One,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    private readonly GraphicsDevice _device;

    public RigComposer(GraphicsDevice device) => _device = device;

    public RenderTarget2D CreateTarget() =>
        new(_device, Size, Size, false, SurfaceFormat.Color, DepthFormat.None, 0, RenderTargetUsage.DiscardContents);

    // pose = the pose to draw (the sprite's own, or slid towards the next frame and breathing - see LiveMotion)
    public void Compose(SpriteBatch batch, RenderTarget2D target, LiveRig rig, string sprite, RigPose pose, float fighterX, float fighterY,
        int facing, ArenaDefinition? arena, long tick)
    {
        var posed = rig.Poses.Sprites[sprite];
        var parts = RigLayout.Layout(rig.Definition, rig.Poses.Body, pose, sprite, posed.Active, rig.Impacts.Contains(sprite));

        var ambient = arena?.Ambient ?? ((byte)255, (byte)255, (byte)255);
        var lights = Lights(arena, fighterX, fighterY - ChestHeight, facing, tick);
        float back = (float)rig.Definition.BackShade;

        _device.SetRenderTarget(target);
        _device.Clear(Color.Transparent);

        foreach (var part in parts)
        {
            float shade = part.Back ? back : 1f;
            var texture = rig.Part(part.Part.Name);
            var origin = new Vector2((float)part.Part.PivotX, (float)part.Part.PivotY);
            var position = new Vector2((float)part.X, (float)part.Y);

            batch.Begin(SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp);
            batch.Draw(texture, position, null, new Color(ambient.Item1 / 255f * shade, ambient.Item2 / 255f * shade, ambient.Item3 / 255f * shade),
                (float)part.Angle, origin, (float)part.Scale, SpriteEffects.None, 0f);
            batch.End();

            if (lights.Count == 0)
                continue;

            // each light, from the side it's on - drawn straight after the part, so the next part covers it
            var maps = rig.LightMaps(part.Part.Name);
            batch.Begin(SpriteSortMode.Deferred, LightBlend, SamplerState.LinearClamp);
            foreach (var (angle, colour) in lights)
            {
                var (first, second, mix) = PartShading.Pick(angle - part.Angle);
                Draw(batch, maps[first], position, origin, part, colour * (float)(1 - mix) * shade);
                Draw(batch, maps[second], position, origin, part, colour * (float)mix * shade);
            }
            batch.End();
        }

        _device.SetRenderTarget(null);
    }

    private static void Draw(SpriteBatch batch, Texture2D map, Vector2 position, Vector2 origin, PlacedPart part, Vector3 colour)
    {
        if (colour.X + colour.Y + colour.Z < 0.004f)
            return;
        batch.Draw(map, position, null, new Color(colour.X, colour.Y, colour.Z, 1f), (float)part.Angle, origin, (float)part.Scale,
            SpriteEffects.None, 0f);
    }

    // which way each light is from the fighter, in the frame's own pixels, and how bright it reaches them
    private static List<(double Angle, Vector3 Colour)> Lights(ArenaDefinition? arena, float x, float y, int facing, long tick)
    {
        var result = new List<(double, Vector3)>();
        if (arena == null)
            return result;

        for (int i = 0; i < arena.Lights.Count; i++)
        {
            var light = arena.Lights[i];
            float dx = light.X - x, dy = light.Y - y;
            float distance = MathF.Sqrt(dx * dx + dy * dy);
            float reach = light.Radius > 0 ? Math.Clamp(1 - distance / light.Radius, 0, 1) : 1;
            float strength = ArenaDefinition.Brightness(light, tick, i) * reach;
            if (strength <= 0.001f)
                continue;

            // the finished frame gets flipped for a fighter facing left, so flip the light the other way first
            if (facing < 0)
                dx = -dx;
            var colour = new Vector3(light.R, light.G, light.B) / 255f * strength;
            result.Add((Math.Atan2(dy, dx), colour));
        }
        return result;
    }
}
