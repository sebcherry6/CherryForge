using CherryForge.Core.Stages;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// CherryForge's own hit effects (MUGEN's fightfx sprites belong to the MUGEN install).
// A quick flash plus a burst of rays - molten orange for hits, white-blue for blocks - and, with gore on,
// blood that sprays off the hit, falls and stains the floor for a while.
public sealed class HitSparks
{
    private readonly List<Spark> _sparks = new();
    private readonly List<Ember> _embers = new();
    private readonly List<Drop> _drops = new();
    private static readonly Color BloodDark = new(70, 4, 8);
    private static readonly Color BloodWet = new(150, 10, 18);
    private const int MaxStains = 160;

    // GameSettings.Gore - the fight screen keeps this in step
    public bool Gore { get; set; } = true;
    private static readonly Color ShardColour = new(150, 165, 185);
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

    // embers drifting up off a burning body - a few each tick while a Meltdown burns someone away
    public void RiseFrom(float left, float top, float right, float bottom, int count)
    {
        for (int i = 0; i < count; i++)
        {
            _embers.Add(new Ember
            {
                X = left + _random.NextSingle() * (right - left),
                Y = top + _random.NextSingle() * (bottom - top),
                VelX = (_random.NextSingle() - 0.5f) * 0.8f,
                VelY = -0.6f - _random.NextSingle() * 1.6f,
                Size = 0.6f + _random.NextSingle() * 1.4f,
                Life = 30 + _random.Next(40),
                Rising = true
            });
        }
    }

    // a body breaking apart: cooled shards and hot chips flying out, then falling
    public void Shatter(float left, float top, float right, float bottom)
    {
        float centreX = (left + right) / 2, centreY = (top + bottom) / 2;
        for (int i = 0; i < 90; i++)
        {
            float x = left + _random.NextSingle() * (right - left);
            float y = top + _random.NextSingle() * (bottom - top);
            float speed = 1.5f + _random.NextSingle() * 3.5f;
            var away = Vector2.Normalize(new Vector2(x - centreX + 0.01f, y - centreY - 10));
            _embers.Add(new Ember
            {
                X = x,
                Y = y,
                VelX = away.X * speed,
                VelY = away.Y * speed - 1.5f,
                Size = 1f + _random.NextSingle() * 2.4f,
                Life = 50 + _random.Next(50),
                Shard = i % 3 != 0
            });
        }
    }

    public void Spawn(float x, float y, SparkKind kind)
    {
        int rays = kind == SparkKind.Heavy ? 12 : 8;
        _sparks.Add(new Spark(x, y, kind, (float)(_random.NextDouble() * MathF.PI), rays));
        if (Gore && kind != SparkKind.Guard)
            Bleed(x, y, kind == SparkKind.Heavy ? 16 : 7);
    }

    // a spray of blood off a hit, mostly flung up and outwards
    private void Bleed(float x, float y, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float angle = -MathF.PI / 2 + (_random.NextSingle() - 0.5f) * 2.8f;
            float speed = 0.8f + _random.NextSingle() * 3.2f;
            _drops.Add(new Drop
            {
                X = x + (_random.NextSingle() - 0.5f) * 6,
                Y = y + (_random.NextSingle() - 0.5f) * 6,
                VelX = MathF.Cos(angle) * speed,
                VelY = MathF.Sin(angle) * speed,
                Size = 0.6f + _random.NextSingle() * 1.3f,
                Life = 300 + _random.Next(240)
            });
        }
        // the floor only holds so much - the oldest stains go first
        int stains = _drops.Count(d => d.Landed);
        while (stains-- > MaxStains)
            _drops.Remove(_drops.First(d => d.Landed));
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
            // rising embers float, everything else falls
            ember.VelY += ember.Rising ? -0.01f : ember.Shard ? 0.12f : 0.05f;
            ember.Age++;
        }
        _embers.RemoveAll(e => e.Age > e.Life);

        foreach (var drop in _drops)
        {
            drop.Age++;
            if (drop.Landed)
                continue;
            drop.X += drop.VelX;
            drop.Y += drop.VelY;
            drop.VelX *= 0.97f;
            drop.VelY += 0.16f;
            // y is up-negative with the floor at 0: a drop that reaches it splats and stays
            if (drop.Y >= 0)
            {
                drop.Y = 0;
                drop.Landed = true;
                drop.Size *= 1.6f + _random.NextSingle();
            }
            else if (drop.Age > 90)
            {
                drop.Age = drop.Life + 1; // flew off somewhere
            }
        }
        _drops.RemoveAll(d => d.Age > d.Life);
    }

    public void Clear()
    {
        _sparks.Clear();
        _embers.Clear();
        _drops.Clear();
    }

    // blood is dark, so it can't go in the additive pass - this is drawn with normal blending, before it
    public void DrawBlood(SpriteBatch batch, Primitives primitives, StageDefinition stage, float cameraX, float cameraY)
    {
        foreach (var drop in _drops)
        {
            var centre = new Vector2(stage.LocalWidth / 2f + drop.X - cameraX, stage.ZOffset + drop.Y - cameraY);
            if (drop.Landed)
            {
                // a flat stain on the floor that dries darker and fades out at the end
                float fade = Math.Clamp((drop.Life - drop.Age) / 60f, 0f, 1f);
                var colour = Color.Lerp(BloodWet, BloodDark, Math.Min(1f, drop.Age / 120f)) * (0.85f * fade);
                var texture = primitives.Circle;
                batch.Draw(texture, centre, null, colour, 0f, new Vector2(texture.Width / 2f),
                    new Vector2(drop.Size * 2.4f, drop.Size * 0.6f) / texture.Width * 2f, SpriteEffects.None, 0f);
            }
            else
            {
                // a falling drop, stretched along the way it's going
                var velocity = new Vector2(drop.VelX, drop.VelY);
                float length = Math.Max(1f, velocity.Length());
                var texture = primitives.Circle;
                batch.Draw(texture, centre, null, BloodWet, MathF.Atan2(drop.VelY, drop.VelX), new Vector2(texture.Width / 2f),
                    new Vector2(drop.Size * (1f + length * 0.6f), drop.Size) / texture.Width * 2f, SpriteEffects.None, 0f);
            }
        }
    }

    // draw with additive blending so overlapping sparks glow
    public void Draw(SpriteBatch batch, Primitives primitives, StageDefinition stage, float cameraX, float cameraY)
    {
        foreach (var ember in _embers)
        {
            float fade = 1f - ember.Age / (float)ember.Life;
            var centre = new Vector2(stage.LocalWidth / 2f + ember.X - cameraX, stage.ZOffset + ember.Y - cameraY);
            // white-hot when fresh, cooling to orange then dark red. Shards are cooled metal, not fire
            var colour = ember.Shard ? Color.Lerp(ShardColour, ForgeColours.Molten, 1f - fade)
                : fade > 0.7f ? ForgeColours.Heat : fade > 0.35f ? ForgeColours.Ember : ForgeColours.Molten;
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

internal sealed class Drop
{
    public float X, Y, VelX, VelY, Size;
    public int Age, Life;
    public bool Landed;
}

internal sealed class Ember
{
    public float X, Y, VelX, VelY, Size;
    public int Age, Life;
    public bool Rising, Shard;
}
