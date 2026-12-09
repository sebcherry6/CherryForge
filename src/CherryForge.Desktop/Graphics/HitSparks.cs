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
    private static readonly Color BloodDark = new(42, 2, 5);
    private static readonly Color BloodWet = new(128, 6, 12);
    private const int MaxStains = 260;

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

    // direction = which way the hit was going (1 = right, -1 = left, 0 = don't know) - blood sprays that way
    public void Spawn(float x, float y, SparkKind kind, int direction = 0)
    {
        int rays = kind == SparkKind.Heavy ? 12 : 8;
        _sparks.Add(new Spark(x, y, kind, (float)(_random.NextDouble() * MathF.PI), rays));

        // hot chips flying off the hit, mostly the way it was going
        int chips = kind == SparkKind.Heavy ? 10 : kind == SparkKind.Light ? 4 : 6;
        for (int i = 0; i < chips; i++)
        {
            float angle = (direction >= 0 ? 0f : MathF.PI) + (_random.NextSingle() - 0.5f) * (direction == 0 ? MathF.Tau : 2.2f);
            float speed = 1.5f + _random.NextSingle() * (kind == SparkKind.Heavy ? 4f : 2.5f);
            _embers.Add(new Ember
            {
                X = x, Y = y,
                VelX = MathF.Cos(angle) * speed, VelY = MathF.Sin(angle) * speed - 0.8f,
                Size = 0.5f + _random.NextSingle() * 0.9f,
                Life = 14 + _random.Next(16),
                Guard = kind == SparkKind.Guard
            });
        }
        if (Gore && kind != SparkKind.Guard)
            Bleed(x, y, direction, kind == SparkKind.Heavy ? 22 : 9, kind == SparkKind.Heavy ? 3.6f : 2.4f);
    }

    // a big gout of it - the cinematics' worst hits and the X-ray breaks
    public void Gush(float x, float y, int direction, int count)
    {
        if (!Gore)
            return;
        Bleed(x, y, direction, count, 5.2f);
        Mist(x, y, direction, 10);
    }

    // a body slammed into the floor: a splash of what's already there, and dust
    public void Slam(float x)
    {
        for (int i = 0; i < 26; i++)
        {
            float side = _random.Next(2) == 0 ? -1 : 1;
            _embers.Add(new Ember
            {
                X = x + side * _random.NextSingle() * 20, Y = -2,
                VelX = side * (0.8f + _random.NextSingle() * 3.2f), VelY = -0.5f - _random.NextSingle() * 2.4f,
                Size = 1.2f + _random.NextSingle() * 2.2f, Life = 26 + _random.Next(20), Shard = true
            });
        }
        if (Gore)
            Bleed(x, -4, 0, 14, 2.6f);
    }

    // drops flung off a hit, most of them the way the hit was going, plus a mist hanging in the air
    private void Bleed(float x, float y, int direction, int count, float force)
    {
        for (int i = 0; i < count; i++)
        {
            float spread = (_random.NextSingle() - 0.5f) * 2.2f;
            float angle = direction == 0
                ? -MathF.PI / 2 + spread * 1.3f
                : (direction > 0 ? -0.55f : MathF.PI + 0.55f) + spread * 0.7f;
            float speed = force * (0.35f + _random.NextSingle() * 0.9f);
            _drops.Add(new Drop
            {
                X = x + (_random.NextSingle() - 0.5f) * 6,
                Y = y + (_random.NextSingle() - 0.5f) * 8,
                VelX = MathF.Cos(angle) * speed,
                VelY = MathF.Sin(angle) * speed,
                Size = 0.5f + _random.NextSingle() * _random.NextSingle() * 2.2f,
                Life = 600 + _random.Next(400)
            });
        }
        Mist(x, y, direction, count / 4);

        // the floor only holds so much - the oldest stains go first
        int stains = _drops.Count(d => d.Landed);
        while (stains-- > MaxStains)
            _drops.Remove(_drops.First(d => d.Landed));
    }

    // a fine red spray that hangs for a moment and spreads
    private void Mist(float x, float y, int direction, int count)
    {
        for (int i = 0; i < count; i++)
        {
            _drops.Add(new Drop
            {
                X = x, Y = y,
                VelX = direction * (0.4f + _random.NextSingle() * 1.2f) + (_random.NextSingle() - 0.5f) * 0.8f,
                VelY = -0.2f - _random.NextSingle() * 0.6f,
                Size = 4 + _random.NextSingle() * 6,
                Life = 18 + _random.Next(14),
                Mist = true
            });
        }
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
            {
                // a fresh splat still spreads out a little
                if (drop.Age - drop.LandedAt < 12)
                    drop.Spread += 0.04f;
                continue;
            }
            drop.X += drop.VelX;
            drop.Y += drop.VelY;
            if (drop.Mist)
            {
                drop.VelX *= 0.9f;
                drop.VelY += 0.01f;
                drop.Size += 0.25f;
                continue;
            }
            drop.VelX *= 0.985f;
            drop.VelY += 0.17f;
            // y is up-negative with the floor at 0: a drop that reaches it splats and stays
            if (drop.Y >= 0)
            {
                drop.Y = _random.NextSingle() * 2;   // a little depth, so stains don't sit in one line
                drop.Landed = true;
                drop.LandedAt = drop.Age;
                drop.Skid = Math.Clamp(drop.VelX * 0.5f, -3f, 3f);
                drop.Size *= 1.4f + _random.NextSingle() * 1.2f;
                drop.Spread = 0.6f;
                // the droplets thrown off the splat, worked out once rather than every frame
                int satellites = 2 + _random.Next(4);
                drop.Satellites = new Vector3[satellites];
                for (int i = 0; i < satellites; i++)
                    drop.Satellites[i] = new Vector3((_random.NextSingle() - 0.5f) * 6, (_random.NextSingle() - 0.5f) * 0.8f,
                        0.25f + _random.NextSingle() * 0.4f);
            }
            else if (drop.Age > 120)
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

    // Blood is dark, so it can't go in the additive pass - it's drawn with normal blending, in two parts:
    // the stains on the floor go down before the fighters (so feet stand in them, not under them), and
    // the blood still in the air goes over them.
    public void DrawStains(SpriteBatch batch, Primitives primitives, StageDefinition stage, float cameraX, float cameraY)
    {
        var texture = primitives.Circle;
        var origin = new Vector2(texture.Width / 2f);
        foreach (var drop in _drops)
        {
            if (!drop.Landed)
                continue;
            var centre = Screen(stage, cameraX, cameraY, drop.X, drop.Y);
            // it dries from wet red to near black, and fades right at the end
            float fade = Math.Clamp((drop.Life - drop.Age) / 90f, 0f, 1f);
            float dry = Math.Min(1f, (drop.Age - drop.LandedAt) / 240f);
            var colour = Color.Lerp(BloodWet, BloodDark, dry) * (0.92f * fade);
            float size = drop.Size * drop.Spread;

            // a splat: one flattened pool, smeared the way it was going, and a few droplets thrown off it
            Ellipse(batch, texture, origin, centre + new Vector2(drop.Skid, 0), size * 2.6f + Math.Abs(drop.Skid) * 1.5f, size * 0.55f, colour);
            foreach (var satellite in drop.Satellites ?? Array.Empty<Vector3>())
            {
                float r = size * satellite.Z;
                Ellipse(batch, texture, origin, centre + new Vector2(satellite.X * size, satellite.Y * size), r * 2.2f, r * 0.5f, colour);
            }
            // fresh ones still catch the light
            if (dry < 0.5f)
                Ellipse(batch, texture, origin, centre + new Vector2(-size * 0.6f, -size * 0.12f), size * 0.7f, size * 0.12f,
                    new Color(255, 120, 110) * (0.35f * (1 - dry * 2) * fade));
        }
    }

    public void DrawBlood(SpriteBatch batch, Primitives primitives, StageDefinition stage, float cameraX, float cameraY)
    {
        var circle = primitives.Circle;
        var origin = new Vector2(circle.Width / 2f);
        foreach (var drop in _drops)
        {
            if (drop.Landed)
                continue;
            var centre = Screen(stage, cameraX, cameraY, drop.X, drop.Y);
            if (drop.Mist)
            {
                float fade = 1f - drop.Age / (float)drop.Life;
                primitives.Dot(batch, centre, drop.Size, new Color(120, 6, 10) * (0.35f * fade), soft: true);
                continue;
            }

            // a flying drop, stretched along the way it's going: a dark rim and a wetter middle
            var velocity = new Vector2(drop.VelX, drop.VelY);
            float length = Math.Max(1f, velocity.Length());
            float angle = MathF.Atan2(drop.VelY, drop.VelX);
            var stretch = new Vector2(drop.Size * (1f + length * 0.7f), drop.Size) / circle.Width * 2f;
            batch.Draw(circle, centre, null, BloodDark, angle, origin, stretch * 1.25f, SpriteEffects.None, 0f);
            batch.Draw(circle, centre, null, BloodWet, angle, origin, stretch, SpriteEffects.None, 0f);
        }
    }

    private static void Ellipse(SpriteBatch batch, Texture2D texture, Vector2 origin, Vector2 centre, float rx, float ry, Color colour) =>
        batch.Draw(texture, centre, null, colour, 0f, origin, new Vector2(rx, ry) / texture.Width * 2f, SpriteEffects.None, 0f);

    private static Vector2 Screen(StageDefinition stage, float cameraX, float cameraY, float x, float y) =>
        new(stage.LocalWidth / 2f + x - cameraX, stage.ZOffset + y - cameraY);

    // draw with additive blending so overlapping sparks glow
    public void Draw(SpriteBatch batch, Primitives primitives, StageDefinition stage, float cameraX, float cameraY)
    {
        foreach (var ember in _embers)
        {
            float fade = 1f - ember.Age / (float)ember.Life;
            var centre = new Vector2(stage.LocalWidth / 2f + ember.X - cameraX, stage.ZOffset + ember.Y - cameraY);
            // white-hot when fresh, cooling to orange then dark red. Shards are cooled metal, not fire
            var colour = ember.Shard ? Color.Lerp(ShardColour, ForgeColours.Molten, 1f - fade)
                : ember.Guard ? Color.Lerp(Color.White, new Color(120, 170, 255), 1f - fade)
                : fade > 0.7f ? ForgeColours.Heat : fade > 0.35f ? ForgeColours.Ember : ForgeColours.Molten;
            primitives.Dot(batch, centre, ember.Size * 3f, colour * (fade * 0.35f), soft: true);
            // fast ones streak along the way they're going
            var velocity = new Vector2(ember.VelX, ember.VelY);
            if (!ember.Rising && velocity.LengthSquared() > 2f)
                primitives.StreakLine(batch, centre - velocity * 1.6f, centre + velocity * 0.4f, colour * fade, ember.Size * 2.2f);
            else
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

            // a flash, a shock ring racing out, and tapered rays - long and short ones in turn
            float pop = t < 0.15f ? t / 0.15f : 1f;
            primitives.Dot(batch, centre, (14f + t * 18f) * size, core * (fade * 0.8f), soft: true);
            primitives.Dot(batch, centre, (6f + t * 3f) * size * pop, Color.White * fade, soft: true);
            primitives.RingAt(batch, centre, (4f + t * 26f) * size, rays * (fade * 0.9f));
            if (spark.Kind == SparkKind.Heavy)
                primitives.RingAt(batch, centre, (2f + t * 44f) * size, core * (fade * 0.5f), 0.35f);

            float inner = (2f + t * 16f) * size;
            for (int i = 0; i < spark.Rays; i++)
            {
                float angle = spark.Angle + i * MathF.Tau / spark.Rays;
                float length = (i % 2 == 0 ? 22f : 11f) * fade * size + 3f;
                var direction = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                primitives.StreakLine(batch, centre + direction * inner, centre + direction * (inner + length), rays * fade, 3f * size);
                primitives.StreakLine(batch, centre + direction * inner, centre + direction * (inner + length * 0.6f), Color.White * (fade * 0.7f), 1.4f * size);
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
    public float X, Y, VelX, VelY, Size, Spread, Skid;
    public int Age, Life, LandedAt;
    public bool Landed, Mist;
    public Vector3[]? Satellites;   // the splat's droplets: x and y offset and size, all times its size
}

internal sealed class Ember
{
    public float X, Y, VelX, VelY, Size;
    public int Age, Life;
    public bool Rising, Shard, Guard;
}
