using CherryForge.Core.Stages;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Draws a CherryForge arena: its hand-drawn layers back to front with parallax, glow layers,
// layers that pulse or drift, and embers rising off the arena's ember sources.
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
    private float _spawnCarry;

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
        }
        if (tick == _lastTick)
            return;
        _lastTick = tick;

        float scale = arena.Scale;
        foreach (var source in arena.Embers)
        {
            _spawnCarry += source.Rate / 60f;
            while (_spawnCarry >= 1f)
            {
                _spawnCarry -= 1f;
                _embers.Add(new Ember
                {
                    X = (source.Left + _random.NextSingle() * (source.Right - source.Left)) * scale,
                    Y = (source.Top + _random.NextSingle() * (source.Bottom - source.Top)) * scale,
                    VelX = (_random.NextSingle() - 0.5f) * 0.3f,
                    VelY = -0.15f - _random.NextSingle() * 0.5f,
                    Size = 0.3f + _random.NextSingle() * 0.7f,
                    Life = 60 + _random.Next(120),
                    Front = source.Front
                });
            }
        }

        foreach (var ember in _embers)
        {
            ember.X += ember.VelX + MathF.Sin((ember.Age + ember.Y) * 0.05f) * 0.08f;
            ember.Y += ember.VelY;
            ember.Age++;
        }
        _embers.RemoveAll(e => e.Age > e.Life);
    }

    private void DrawEmbers(SpriteBatch batch, bool front, float cameraX, float cameraY, Matrix transform)
    {
        batch.Begin(blendState: Glow, samplerState: SamplerState.LinearClamp, transformMatrix: transform);
        foreach (var ember in _embers)
        {
            if (ember.Front != front)
                continue;

            // fade in, then cool and fade out
            float life = ember.Age / (float)ember.Life;
            float alpha = Math.Min(1f, life * 6f) * (1f - life);
            var colour = life < 0.4f ? ForgeColours.Heat : life < 0.7f ? ForgeColours.Ember : ForgeColours.Molten;
            var centre = new Vector2(WorldView.Width / 2f + ember.X - cameraX, ember.Y - cameraY);
            _primitives.Dot(batch, centre, ember.Size * 3f, colour * (alpha * 0.3f), soft: true);
            _primitives.Dot(batch, centre, ember.Size, colour * alpha, soft: true);
        }
        batch.End();
    }

    private sealed class Ember
    {
        public float X, Y, VelX, VelY, Size;
        public int Age, Life;
        public bool Front;
    }
}
