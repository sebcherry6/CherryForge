using CherryForge.Core.Stages;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Draws a CherryForge arena: its hand-drawn layers back to front with parallax, glow layers,
// layers that pulse or drift, and particles off the arena's sources (embers, ash, rain, sparks, dust).
// Layers are drawn at Scale (drawing pixels -> stage units), which the world target's own
// scale-up undoes, so the art reaches the screen at the size it was painted.
public sealed class ArenaRenderer
{
    // the textures are premultiplied, so a glow is just "add the colour on top"
    private static readonly BlendState Glow = new()
    {
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.One,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    private readonly SpriteTextureCache _cache;
    private readonly Primitives _primitives;
    private readonly List<Ember> _embers = new();
    private readonly Random _random = new(5);
    private ArenaDefinition? _embersFor;
    private long _lastTick = -1;
    private float[] _spawnCarry = Array.Empty<float>();

    public ArenaRenderer(SpriteTextureCache cache, Primitives primitives)
    {
        _cache = cache;
        _primitives = primitives;
    }

    // front = false: everything behind the fighters; true: everything in front of them
    public void Draw(SpriteBatch batch, ArenaDefinition arena, bool front, float cameraX, float cameraY, long tick, Matrix transform)
    {
        if (!front)
            UpdateEmbers(arena, tick);

        bool open = false;
        BlendState? current = null;
        float scale = arena.Scale;

        foreach (var layer in arena.Layers)
        {
            if (layer.Front != front)
                continue;
            var texture = _cache.GetImage(layer.Image);
            if (texture == null)
                continue;

            var blend = layer.Additive ? Glow : BlendState.AlphaBlend;
            if (!open || blend != current)
            {
                if (open)
                    batch.End();
                batch.Begin(blendState: blend, samplerState: SamplerState.LinearClamp, transformMatrix: transform);
                open = true;
                current = blend;
            }

            var tint = Color.White * Opacity(layer, tick);
            float x = WorldView.Width / 2f + layer.X * scale - cameraX * layer.Parallax;
            float y = layer.Y * scale - cameraY * layer.Parallax;

            if (!layer.Tile)
            {
                batch.Draw(texture, new Vector2(x, y), null, tint, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
                continue;
            }

            // repeat across the whole screen, drifting if the layer scrolls
            float width = texture.Width * scale;
            x += layer.ScrollX * scale * tick;
            float first = x % width;
            if (first > 0)
                first -= width;
            for (float tileX = first; tileX < WorldView.Width; tileX += width)
                batch.Draw(texture, new Vector2(tileX, y), null, tint, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
        }

        if (open)
            batch.End();

        DrawEmbers(batch, front, cameraX, cameraY, transform);
    }

    // a pulsing layer breathes between its two opacities
    private static float Opacity(ArenaLayer layer, long tick)
    {
        if (layer.PulseSpeed <= 0)
            return layer.PulseMax;
        float wave = 0.5f + 0.5f * MathF.Sin(tick / 60f * layer.PulseSpeed * MathF.Tau);
        return layer.PulseMin + (layer.PulseMax - layer.PulseMin) * wave;
    }

    private void UpdateEmbers(ArenaDefinition arena, long tick)
    {
        if (_embersFor != arena || tick < _lastTick)
        {
            _embers.Clear();
            _embersFor = arena;
            _spawnCarry = new float[arena.Embers.Count];
        }
        if (tick == _lastTick)
            return;
        _lastTick = tick;

        float scale = arena.Scale;
        for (int i = 0; i < arena.Embers.Count; i++)
        {
            var source = arena.Embers[i];
            _spawnCarry[i] += source.Rate / 60f;
            while (_spawnCarry[i] >= 1f)
            {
                _spawnCarry[i] -= 1f;
                float x = (source.Left + _random.NextSingle() * (source.Right - source.Left)) * scale;
                float y = (source.Top + _random.NextSingle() * (source.Bottom - source.Top)) * scale;
                if (source.Kind == "sparks")
                {
                    // sparks come in little bursts from one spot
                    int burst = 4 + _random.Next(5);
                    for (int b = 0; b < burst; b++)
                        _embers.Add(Spawn(source, x, y));
                }
                else
                {
                    _embers.Add(Spawn(source, x, y));
                }
            }
        }

        foreach (var ember in _embers)
        {
            switch (ember.Kind)
            {
                case "sparks":
                    ember.VelY += 0.06f;  // they fall
                    break;
                case "ash":
                    ember.X += MathF.Sin((ember.Age + ember.Y) * 0.03f) * 0.12f;
                    break;
                case "rain":
                    break;
                default:
                    ember.X += MathF.Sin((ember.Age + ember.Y) * 0.05f) * 0.08f;
                    break;
            }
            ember.X += ember.VelX;
            ember.Y += ember.VelY;
            ember.Age++;
        }
        _embers.RemoveAll(e => e.Age > e.Life);
    }

    // how each kind starts off: speed, size and how long it lasts (in ticks)
    private Ember Spawn(EmberSource source, float x, float y)
    {
        float r1 = _random.NextSingle(), r2 = _random.NextSingle(), r3 = _random.NextSingle();
        var ember = new Ember { X = x, Y = y, Front = source.Front, Kind = source.Kind };
        switch (source.Kind)
        {
            case "ash":
                ember.VelX = (r1 - 0.5f) * 0.2f;
                ember.VelY = 0.1f + r2 * 0.25f;
                ember.Size = 0.4f + r3 * 0.6f;
                ember.Life = 240 + _random.Next(240);
                break;
            case "rain":
                ember.VelX = -0.4f - r1 * 0.2f;
                ember.VelY = 4f + r2 * 2f;
                ember.Size = 0.3f + r3 * 0.3f;
                ember.Life = 30 + _random.Next(40);
                break;
            case "sparks":
                ember.VelX = (r1 - 0.5f) * 3f;
                ember.VelY = -0.5f - r2 * 1.5f;
                ember.Size = 0.3f + r3 * 0.3f;
                ember.Life = 20 + _random.Next(30);
                break;
            case "dust":
                ember.VelX = (r1 - 0.5f) * 0.16f;
                ember.VelY = (r2 - 0.5f) * 0.1f;
                ember.Size = 0.2f + r3 * 0.3f;
                ember.Life = 200 + _random.Next(200);
                break;
            default:
                ember.VelX = (r1 - 0.5f) * 0.3f;
                ember.VelY = -0.15f - r2 * 0.5f;
                ember.Size = 0.3f + r3 * 0.7f;
                ember.Life = 60 + _random.Next(120);
                break;
        }
        return ember;
    }

    private static readonly Color Ash = new(118, 112, 106);
    private static readonly Color Rain = new(150, 172, 205);
    private static readonly Color Dust = new(255, 236, 200);

    private void DrawEmbers(SpriteBatch batch, bool front, float cameraX, float cameraY, Matrix transform)
    {
        // light first (embers, rain, sparks, dust add on), then ash, which covers instead
        batch.Begin(blendState: Glow, samplerState: SamplerState.LinearClamp, transformMatrix: transform);
        foreach (var ember in _embers)
        {
            if (ember.Front != front || ember.Kind == "ash")
                continue;

            // fade in, then fade out
            float life = ember.Age / (float)ember.Life;
            float alpha = Math.Min(1f, life * 6f) * (1f - life);
            var centre = new Vector2(WorldView.Width / 2f + ember.X - cameraX, ember.Y - cameraY);
            switch (ember.Kind)
            {
                case "rain":
                    _primitives.Line(batch, centre, centre - new Vector2(ember.VelX, ember.VelY) * 2.2f, Rain * (alpha * 0.35f), ember.Size);
                    break;
                case "dust":
                    _primitives.Dot(batch, centre, ember.Size, Dust * (alpha * 0.25f), soft: true);
                    break;
                case "sparks":
                    var spark = life < 0.5f ? ForgeColours.Heat : ForgeColours.Ember;
                    _primitives.Dot(batch, centre, ember.Size * 2.5f, spark * (alpha * 0.35f), soft: true);
                    _primitives.Dot(batch, centre, ember.Size, spark * alpha, soft: true);
                    break;
                default:
                    // embers cool as they rise
                    var colour = life < 0.4f ? ForgeColours.Heat : life < 0.7f ? ForgeColours.Ember : ForgeColours.Molten;
                    _primitives.Dot(batch, centre, ember.Size * 3f, colour * (alpha * 0.3f), soft: true);
                    _primitives.Dot(batch, centre, ember.Size, colour * alpha, soft: true);
                    break;
            }
        }
        batch.End();

        batch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.LinearClamp, transformMatrix: transform);
        foreach (var ember in _embers)
        {
            if (ember.Front != front || ember.Kind != "ash")
                continue;
            float life = ember.Age / (float)ember.Life;
            float alpha = Math.Min(1f, life * 4f) * (1f - life);
            var centre = new Vector2(WorldView.Width / 2f + ember.X - cameraX, ember.Y - cameraY);
            _primitives.Dot(batch, centre, ember.Size, Ash * (alpha * 0.7f), soft: true);
        }
        batch.End();
    }

    private sealed class Ember
    {
        public float X, Y, VelX, VelY, Size;
        public int Age, Life;
        public bool Front;
        public string Kind = "embers";
    }
}
