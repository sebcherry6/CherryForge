using CherryForge.Branding;
using CherryForge.Core.Stages;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// CherryForge's own hit effects (MUGEN's fightfx sprites belong to the MUGEN install).
// A quick flash plus a burst of rays - cherry red for hits, white for blocks.
public sealed class HitSparks
{
    private readonly List<Spark> _sparks = new();
    private readonly Random _random = new(7);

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
    }

    public void Clear() => _sparks.Clear();

    // draw with additive blending so overlapping sparks glow
    public void Draw(SpriteBatch batch, Primitives primitives, StageDefinition stage, float cameraX, float cameraY)
    {
        foreach (var spark in _sparks)
        {
            float t = spark.Age / (float)spark.Life;
            float fade = 1f - t;
            var centre = new Vector2(stage.LocalWidth / 2f + spark.X - cameraX, stage.ZOffset + spark.Y - cameraY);

            var (core, rays, size) = spark.Kind switch
            {
                SparkKind.Heavy => (BrandColours.SecondaryAccent, BrandColours.PrimaryAccent, 1.5f),
                SparkKind.Guard => (BrandColours.Text, new Color(120, 170, 255), 0.8f),
                _ => (BrandColours.SecondaryAccent, BrandColours.PrimaryAccent, 1f)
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
