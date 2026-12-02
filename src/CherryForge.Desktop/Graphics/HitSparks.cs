using CherryForge.Core.Stages;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// CherryForge's own hit effects (MUGEN's fightfx sprites belong to the MUGEN install).
// A quick flash plus a burst of rays - molten orange for hits, white-blue for blocks.
public sealed class HitSparks
{
    private readonly List<Spark> _sparks = new();
    private readonly List<Ember> _embers = new();
    private readonly Random _random = new(7);

    // a KO bursts into embers that fly up, arc over and fade as they fall
    public void KnockOutBurst(float x, float y)
    {
        for (int i = 0; i < 48; i++)
        {
            float angle = -MathF.PI / 2 + (_random.NextSingle() - 0.5f) * 2.4f;
            float speed = 1.2f + _random.NextSingle() * 3.4f;
            _embers.Add(new Ember
            {
                X = x + (_random.NextSingle() - 0.5f) * 30,
                Y = y - 20 - _random.NextSingle() * 60,
                VelX = MathF.Cos(angle) * speed,
                VelY = MathF.Sin(angle) * speed,
                Size = 0.8f + _random.NextSingle() * 1.6f,
                Life = 50 + _random.Next(50)
            });
        }
    }

    public void Spawn(float x, float y, SparkKind kind)
    {
        int rays = kind == SparkKind.Heavy ? 12 : 8;
        _sparks.Add(new Spark(x, y, kind, (float)(_random.NextDouble() * MathF.PI), rays));
    }

    public void Update()
    {
        foreach (var spark in _sparks)
            spark.Age++;
        _sparks.RemoveAll(s => s.Age > s.Life);

        foreach (var ember in _embers)
        {
            ember.X += ember.VelX;
            ember.Y += ember.VelY;
            ember.VelX *= 0.98f;
            ember.VelY += 0.05f;
            ember.Age++;
        }
        _embers.RemoveAll(e => e.Age > e.Life);
    }

    public void Clear()
    {
        _sparks.Clear();
        _embers.Clear();
    }

    // draw with additive blending so overlapping sparks glow
    public void Draw(SpriteBatch batch, Primitives primitives, StageDefinition stage, float cameraX, float cameraY)
    {
        foreach (var ember in _embers)
        {
            float fade = 1f - ember.Age / (float)ember.Life;
            var centre = new Vector2(stage.LocalWidth / 2f + ember.X - cameraX, stage.ZOffset + ember.Y - cameraY);
            // white-hot when fresh, cooling to orange then dark red
            var colour = fade > 0.7f ? ForgeColours.Heat : fade > 0.35f ? ForgeColours.Ember : ForgeColours.Molten;
            primitives.Dot(batch, centre, ember.Size * 3f, colour * (fade * 0.35f), soft: true);
            primitives.Dot(batch, centre, ember.Size, colour * fade, soft: true);
        }

        foreach (var spark in _sparks)
        {
            float t = spark.Age / (float)spark.Life;
            float fade = 1f - t;
            var centre = new Vector2(stage.LocalWidth / 2f + spark.X - cameraX, stage.ZOffset + spark.Y - cameraY);

            var (core, rays, size) = spark.Kind switch
            {
                SparkKind.Heavy => (ForgeColours.Heat, ForgeColours.Molten, 1.5f),
                SparkKind.Guard => (ForgeColours.Steel, new Color(120, 170, 255), 0.8f),
                _ => (ForgeColours.Ember, ForgeColours.Molten, 1f)
            };

            primitives.Dot(batch, centre, (10f + t * 14f) * size, core * fade, soft: true);
            primitives.Dot(batch, centre, (4f + t * 3f) * size, Color.White * fade, soft: true);

            float inner = (3f + t * 18f) * size;
            float outer = inner + (12f * fade + 2f) * size;
            for (int i = 0; i < spark.Rays; i++)
            {
                float angle = spark.Angle + i * MathF.Tau / spark.Rays;
                var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                primitives.Line(batch, centre + direction * inner, centre + direction * outer, rays * fade, 1.5f);
            }
        }
    }

    private sealed class Spark
    {
        public float X { get; }
        public float Y { get; }
        public SparkKind Kind { get; }
        public float Angle { get; }
        public int Rays { get; }
        public int Life => Kind == SparkKind.Heavy ? 16 : 11;
        public int Age { get; set; }

        public Spark(float x, float y, SparkKind kind, float angle, int rays)
        {
            X = x;
            Y = y;
            Kind = kind;
            Angle = angle;
            Rays = rays;
        }
    }
}

public enum SparkKind { Light, Heavy, Guard }

internal sealed class Ember
{
    public float X, Y, VelX, VelY, Size;
    public int Age, Life;
}
