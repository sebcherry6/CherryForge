using CherryForge.Core.Fight;
using CherryForge.Core.Stages;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// The arena answering the fight: dust and grit kicked up where someone hits the floor, the wall shedding
// debris when someone's bounced off it, the ceiling raining dust and chips on a knockout, sparks spitting from
// the lights, steam venting now and then, and the lights stuttering on the big hits. All of it is just for
// show - nothing here touches the fight, so it's the same in a replay or online.
//
// Positions are the fight's: x from the middle of the stage, y down from the floor (so above it is below 0).
public sealed class ArenaReactions
{
    private enum Bit { Dust, Debris, Spark, Steam }

    private struct Particle
    {
        public Bit Kind;
        public float X, Y, VelX, VelY, Size, Angle, Turn;
        public int Age, Life;
        public Color Colour;
        public bool Bounced;
    }

    // what an arena's made of: the colour of its dust, its debris and its sparks, whether it has steam vents,
    // and how often its lights stutter on their own
    private sealed record Style(Color Dust, Color Debris, Color Spark, bool Steam, int StutterEvery, bool Glass = false);

    private static readonly Style Industrial = new(new Color(96, 84, 74), new Color(58, 46, 40), new Color(255, 160, 60), true, 0);
    private static readonly Style Rooftop = new(new Color(110, 112, 118), new Color(70, 72, 78), new Color(170, 210, 255), false, 420);
    private static readonly Style Lab = new(new Color(150, 160, 170), new Color(150, 200, 220), new Color(160, 220, 255), true, 300, Glass: true);
    private static readonly Style Pit = new(new Color(104, 86, 66), new Color(70, 56, 42), new Color(255, 150, 60), false, 0);
    private static readonly Style Flesh = new(new Color(90, 30, 40), new Color(60, 16, 24), new Color(255, 80, 110), true, 360);

    private const float Gravity = 0.45f;
    // about the top of the screen, in stage units above the floor
    private const float Ceiling = -760f;

    private readonly List<Particle> _particles = new();
    private readonly Random _random = new(77);
    private Style _style = Industrial;
    private float _halfWidth = 600f;
    private int _stutter;
    private int _stutterLength = 1;
    private int _nextVent = 200;
    private int _nextStutter = 300;

    public void SetArena(string id, float halfWidth)
    {
        _style = id switch
        {
            "cindrex-rooftop" => Rooftop,
            "sub-level-nine" => Lab,
            "the-pit" => Pit,
            "heart-chamber" => Flesh,
            _ => Industrial
        };
        _halfWidth = Math.Max(300f, halfWidth);
        _particles.Clear();
        _stutter = 0;
    }

    // how dark the room is this tick from the lights stuttering (0 = lit as normal)
    public float Dim
    {
        get
        {
            if (_stutter <= 0)
                return 0f;
            // a stutter isn't one dip: the lights catch and drop again a couple of times
            float t = 1f - _stutter / (float)_stutterLength;
            float flick = ((_stutter / 2) % 2 == 0) ? 1f : 0.35f;
            return 0.55f * flick * (1f - t * 0.6f);
        }
    }

    public void React(MatchEvent e)
    {
        switch (e.Kind)
        {
            case MatchEventKind.FloorImpact:
                Burst(Bit.Dust, e.X, -4f, 10, spreadX: 5f, upward: 1.2f, size: 26f, life: 46);
                Burst(Bit.Debris, e.X, -6f, 6, spreadX: 4f, upward: 5f, size: 5f, life: 70);
                if (_style == Industrial || _style == Pit)
                    Burst(Bit.Spark, e.X, -4f, 4, spreadX: 6f, upward: 4f, size: 3f, life: 22);
                break;
            case MatchEventKind.WallBounce:
            {
                // the wall's on whichever side they hit: debris sprays back off it, the ceiling sheds some too
                float away = e.X > 0 ? -1f : 1f;
                for (int i = 0; i < 14; i++)
                    Add(Bit.Debris, e.X, e.Y + Range(-60f, 60f), away * Range(2f, 9f), Range(-6f, 1f), Range(3f, 8f), 80);
                Burst(Bit.Dust, e.X, e.Y, 8, spreadX: 3f, upward: 0.5f, size: 34f, life: 50);
                Burst(Bit.Spark, e.X, e.Y, 10, spreadX: 7f, upward: 5f, size: 3f, life: 24);
                FromCeiling(e.X, 140f, 10);
                Stutter(10);
                break;
            }
            case MatchEventKind.KnockOut:
                FromCeiling(e.X, _halfWidth * 0.8f, 26);
                Burst(Bit.Dust, e.X, -4f, 14, spreadX: 7f, upward: 1.5f, size: 34f, life: 60);
                Stutter(18);
                break;
            case MatchEventKind.CinematicImpact:
            case MatchEventKind.MeltdownFinish:
                FromCeiling(e.X, _halfWidth * 0.6f, 16);
                Burst(Bit.Spark, e.X, e.Y, 12, spreadX: 8f, upward: 6f, size: 3f, life: 26);
                Stutter(12);
                break;
            case MatchEventKind.HeavyHit:
                // the room feels the big ones: a trickle of dust from above, now and then
                if (_random.NextDouble() < 0.3)
                    FromCeiling(e.X, 220f, 4);
                if (_style.StutterEvery > 0 && _random.NextDouble() < 0.2)
                    Stutter(4);
                break;
            case MatchEventKind.ProjectileClash:
                Burst(Bit.Spark, e.X, e.Y, 14, spreadX: 8f, upward: 4f, size: 3f, life: 26);
                Stutter(6);
                break;
        }
    }

    public void Update()
    {
        if (_stutter > 0)
            _stutter--;

        // steam from the vents now and then, near the floor at either side
        if (_style.Steam && --_nextVent <= 0)
        {
            float x = (_random.Next(2) == 0 ? -1f : 1f) * _halfWidth * Range(0.45f, 0.85f);
            for (int i = 0; i < 18; i++)
                Add(Bit.Steam, x + Range(-10f, 10f), -10f, Range(-0.6f, 0.6f), Range(-3.4f, -1.6f), Range(16f, 30f), _random.Next(50, 90));
            _nextVent = _random.Next(240, 480);
        }
        // and lights that stutter on their own
        if (_style.StutterEvery > 0 && --_nextStutter <= 0)
        {
            Stutter(_random.Next(3, 8));
            if (_random.NextDouble() < 0.5)
                Burst(Bit.Spark, Range(-_halfWidth, _halfWidth) * 0.7f, Ceiling + 120f, 6, spreadX: 2f, upward: 0f, size: 2.5f, life: 40);
            _nextStutter = _random.Next(_style.StutterEvery, _style.StutterEvery * 2);
        }

        for (int i = _particles.Count - 1; i >= 0; i--)
        {
            var p = _particles[i];
            p.Age++;
            if (p.Age >= p.Life)
            {
                _particles.RemoveAt(i);
                continue;
            }
            switch (p.Kind)
            {
                case Bit.Dust:
                    p.VelX *= 0.92f;
                    p.VelY = p.VelY * 0.92f - 0.03f;
                    break;
                case Bit.Steam:
                    p.VelX = p.VelX * 0.97f + Range(-0.08f, 0.08f);
                    p.VelY *= 0.985f;
                    break;
                default:
                    p.VelY += p.Kind == Bit.Spark ? Gravity * 0.7f : Gravity;
                    p.Angle += p.Turn;
                    break;
            }
            p.X += p.VelX;
            p.Y += p.VelY;
            // debris and sparks bounce once off the floor, then skid to a stop
            if ((p.Kind is Bit.Debris or Bit.Spark) && p.Y > 0f)
            {
                p.Y = 0f;
                p.VelY = p.Bounced ? 0f : -p.VelY * 0.32f;
                p.VelX *= 0.55f;
                p.Turn *= 0.5f;
                p.Bounced = true;
            }
            _particles[i] = p;
        }
    }

    // dust, debris and steam - drawn over the arena with the fighters, before the sparks
    public void Draw(SpriteBatch batch, Primitives primitives, StageDefinition stage, float cameraX, float cameraY)
    {
        foreach (var p in _particles)
        {
            if (p.Kind == Bit.Spark)
                continue;
            var at = Screen(stage, cameraX, cameraY, p.X, p.Y);
            float t = p.Age / (float)p.Life;
            switch (p.Kind)
            {
                case Bit.Dust:
                    primitives.Dot(batch, at, p.Size * (0.8f + 1.6f * t), p.Colour * (0.42f * (1f - t)), soft: true);
                    break;
                case Bit.Steam:
                    primitives.Dot(batch, at, p.Size * (0.7f + 1.8f * t), p.Colour * (0.28f * MathF.Sin(MathF.PI * Math.Min(1f, t * 1.3f))), soft: true);
                    break;
                default:
                    float fade = t > 0.8f ? (1f - t) / 0.2f : 1f;
                    batch.Draw(primitives.Pixel, at, null, p.Colour * fade, p.Angle, new Vector2(0.5f, 0.5f),
                        new Vector2(p.Size, p.Size * 0.65f), SpriteEffects.None, 0f);
                    break;
            }
        }
    }

    // sparks, added on (draw it in an additive batch, like the hit sparks)
    public void DrawSparks(SpriteBatch batch, Primitives primitives, StageDefinition stage, float cameraX, float cameraY)
    {
        foreach (var p in _particles)
        {
            if (p.Kind != Bit.Spark)
                continue;
            var at = Screen(stage, cameraX, cameraY, p.X, p.Y);
            float fade = 1f - p.Age / (float)p.Life;
            var velocity = new Vector2(p.VelX, p.VelY);
            primitives.StreakLine(batch, at - velocity * 1.4f, at, p.Colour * fade, p.Size);
            primitives.Dot(batch, at, p.Size * 2.5f, p.Colour * (0.3f * fade), soft: true);
        }
    }

    private static Vector2 Screen(StageDefinition stage, float cameraX, float cameraY, float x, float y) =>
        new(stage.LocalWidth / 2f + x - cameraX, stage.ZOffset + y - cameraY);

    // ---- making things ----

    private void Stutter(int ticks)
    {
        if (ticks > _stutter)
        {
            _stutter = ticks;
            _stutterLength = ticks;
        }
    }

    // dust and chips falling from above, somewhere over x
    private void FromCeiling(float x, float spread, int count)
    {
        for (int i = 0; i < count; i++)
        {
            float at = x + Range(-spread, spread);
            float high = Ceiling + Range(-40f, 80f);
            if (i % 3 == 0)
                Add(Bit.Dust, at, high, Range(-0.4f, 0.4f), Range(1.5f, 3.5f), Range(18f, 30f), 60);
            else
                Add(Bit.Debris, at, high, Range(-1f, 1f), Range(0f, 3f), Range(2.5f, 7f), 120);
        }
    }

    private void Burst(Bit kind, float x, float y, int count, float spreadX, float upward, float size, int life)
    {
        for (int i = 0; i < count; i++)
            Add(kind, x + Range(-12f, 12f), y, Range(-spreadX, spreadX), -Range(upward * 0.3f, upward), size * Range(0.6f, 1.3f),
                (int)(life * Range(0.7f, 1.2f)));
    }

    private void Add(Bit kind, float x, float y, float velX, float velY, float size, int life)
    {
        if (_particles.Count > 600)
            return;
        var colour = kind switch
        {
            Bit.Dust => _style.Dust,
            Bit.Steam => new Color(200, 205, 210),
            Bit.Spark => Color.Lerp(_style.Spark, Color.White, (float)_random.NextDouble() * 0.5f),
            _ => _style.Glass && _random.NextDouble() < 0.6 ? _style.Debris * 0.7f : Color.Lerp(_style.Debris, Color.Black, (float)_random.NextDouble() * 0.4f)
        };
        _particles.Add(new Particle
        {
            Kind = kind, X = x, Y = y, VelX = velX, VelY = velY, Size = size, Life = Math.Max(2, life),
            Angle = (float)(_random.NextDouble() * MathF.Tau), Turn = Range(-0.3f, 0.3f), Colour = colour
        });
    }

    private float Range(float low, float high) => low + (float)_random.NextDouble() * (high - low);
}
