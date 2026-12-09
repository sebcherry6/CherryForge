using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Everything the fight throws on screen that isn't a fighter or a spark: ki (the power-up aura, blasts and
// beams), and the cinematics - the camera closing in, black bars, the arena dropping into darkness, speed
// lines, white flashes, inverted impact frames, the red X-ray crack, the slam. All of it is worked out from
// the Match each tick and never touches the fight itself.
public sealed class FightFx
{
    private readonly Random _random = new(77);
    private readonly List<Mote> _motes = new();
    private readonly Dictionary<Character, Color> _kiColours = new();

    // the camera: how close in, and where it's looking (stage coordinates)
    public float Zoom { get; private set; } = 1f;
    public Vector2 Focus { get; private set; }
    public float Letterbox { get; private set; }

    private float _dark;             // the arena dropping into darkness behind the fighters
    private int _flash, _impact, _xray, _slam, _energy;
    private Vector2 _xrayAt, _energyAt;
    private Fighter? _beatAttacker;
    private int _beatIndex = -1;
    private bool _speedLines;
    private string _shout = "";
    private int _shoutTime;

    public bool InCinematic { get; private set; }

    private sealed class Mote
    {
        public Fighter Owner = null!;
        public float X, Y, VelX, VelY, Size;
        public int Age, Life;
        public bool Bolt;
    }

    // a fighter's ki colour: the colour of their ki blast, or molten if they haven't got one
    public Color KiColour(Character character)
    {
        if (_kiColours.TryGetValue(character, out var colour))
            return colour;
        var energy = character.States.Values.Select(s => s.Projectile?.Energy).FirstOrDefault(e => e != null);
        colour = energy == null ? ForgeColours.Molten : new Color(energy.R, energy.G, energy.B);
        _kiColours[character] = colour;
        return colour;
    }

    public void Reset()
    {
        Zoom = 1f;
        Letterbox = 0f;
        _dark = 0f;
        _flash = _impact = _xray = _slam = _energy = _shoutTime = 0;
        _beatIndex = -1;
        _beatAttacker = null;
        _motes.Clear();
    }

    // once a tick, after the Match has stepped
    public void Update(Match match, HitSparks sparks, bool gore)
    {
        var cinematic = match.Cinematic;
        InCinematic = cinematic != null;

        if (cinematic is { } c)
        {
            var mid = new Vector2((c.Attacker.X.ToFloat() + c.Victim.X.ToFloat()) / 2,
                Math.Min(c.Attacker.Y.ToFloat(), c.Victim.Y.ToFloat()) - 45);
            Focus = Vector2.Lerp(Focus, mid, 0.25f);

            if (c.BeatIndex != _beatIndex || c.Attacker != _beatAttacker)
            {
                _beatIndex = c.BeatIndex;
                _beatAttacker = c.Attacker;
                StartBeat(c, sparks, gore);
            }
        }
        else
        {
            _beatIndex = -1;
            _beatAttacker = null;
            _speedLines = false;
            Focus = Vector2.Lerp(Focus, new Vector2(match.CameraX.ToFloat(), match.CameraY.ToFloat() - 60), 0.2f);
        }

        float zoomTarget = cinematic?.Beat.Zoom ?? 1f;
        Zoom += (zoomTarget - Zoom) * (zoomTarget > Zoom ? 0.22f : 0.1f);
        Letterbox += ((cinematic != null ? 1f : 0f) - Letterbox) * 0.14f;
        bool blackout = cinematic is { } b && (b.Beat.Has("blackout") || b.IsMeltdown);
        _dark += ((blackout ? 0.82f : cinematic != null ? 0.45f : 0f) - _dark) * 0.12f;

        if (_flash > 0) _flash--;
        if (_impact > 0) _impact--;
        if (_xray > 0) _xray--;
        if (_slam > 0) _slam--;
        if (_energy > 0) _energy--;
        if (_shoutTime > 0) _shoutTime--;

        UpdateMotes(match);
    }

    private void StartBeat(CinematicState c, HitSparks sparks, bool gore)
    {
        var beat = c.Beat;
        var chest = new Vector2(c.Victim.X.ToFloat(), c.Victim.Y.ToFloat() - 48);
        int away = c.Victim.X >= c.Attacker.X ? 1 : -1;
        _speedLines = beat.Has("speedlines") || beat.Has("zoom");

        if (beat.Has("flash")) _flash = 7;
        if (beat.Has("impact")) _impact = 4;
        if (beat.Has("xray"))
        {
            _xray = 30;
            _xrayAt = chest;
            Shout(_random.Next(3) switch { 0 => "CRACK!", 1 => "SNAP!", _ => "BREAK!" });
        }
        if (beat.Has("slam"))
        {
            _slam = 24;
            sparks.Slam(c.Victim.X.ToFloat());
            Shout("SLAM!");
        }
        if (beat.Has("energy"))
        {
            _energy = 34;
            _energyAt = chest;
            _flash = Math.Max(_flash, 10);
            sparks.KnockOutBurst(chest.X, chest.Y);
        }
        if (gore && (beat.Has("blood") || beat.Has("xray")) && beat.Damage > 0)
            sparks.Gush(chest.X, chest.Y, away, beat.Has("xray") ? 34 : 20);
        else if (gore && c.IsMeltdown && (beat.Has("blood") || beat.Has("xray")))
            sparks.Gush(chest.X, chest.Y, away, 26);
    }

    private void Shout(string text)
    {
        _shout = text;
        _shoutTime = 34;
    }

    // ---- ki: the power-up aura ------------------------------------------------------------------

    private void UpdateMotes(Match match)
    {
        foreach (var fighter in new[] { match.P1, match.P2 })
        {
            if (!fighter.IsCharging)
                continue;
            float x = fighter.X.ToFloat(), y = fighter.Y.ToFloat();
            // flames licking up round them, and now and then a crackle of lightning
            for (int i = 0; i < 3; i++)
            {
                _motes.Add(new Mote
                {
                    Owner = fighter,
                    X = x + (_random.NextSingle() - 0.5f) * 34,
                    Y = y - _random.NextSingle() * 10,
                    VelX = (_random.NextSingle() - 0.5f) * 0.4f,
                    VelY = -1.2f - _random.NextSingle() * 1.8f,
                    Size = 3 + _random.NextSingle() * 5,
                    Life = 22 + _random.Next(18)
                });
            }
            if (_random.Next(7) == 0)
            {
                _motes.Add(new Mote
                {
                    Owner = fighter, Bolt = true,
                    X = x + (_random.NextSingle() - 0.5f) * 40, Y = y - 20 - _random.NextSingle() * 60,
                    Size = 14 + _random.NextSingle() * 16, Life = 4
                });
            }
        }

        foreach (var mote in _motes)
        {
            mote.Age++;
            mote.X += mote.VelX;
            mote.Y += mote.VelY;
            mote.Size *= 0.985f;
        }
        _motes.RemoveAll(m => m.Age > m.Life);
    }

    // additive, over the fighters
    public void DrawAuras(SpriteBatch batch, Primitives primitives, Match match, StageDefinition stage,
        float cameraX, float cameraY, long tick)
    {
        foreach (var fighter in new[] { match.P1, match.P2 })
        {
            if (!fighter.IsCharging)
                continue;
            var colour = KiColour(fighter.Character);
            var feet = Screen(stage, cameraX, cameraY, fighter.X.ToFloat(), fighter.Y.ToFloat());
            float flicker = 0.75f + 0.25f * MathF.Sin(tick * 0.9f + fighter.PlayerNumber);
            float full = fighter.Ki / (float)Fighter.MaxKi;

            // a body of light round them, a hot core, and a ring of it on the floor
            for (int i = 0; i < 5; i++)
                primitives.Dot(batch, feet + new Vector2(0, -12 - i * 14), 26 - i * 2 + full * 6, colour * (0.16f * flicker), soft: true);
            primitives.Dot(batch, feet + new Vector2(0, -40), 16, Color.White * (0.12f * flicker), soft: true);
            DrawEllipse(batch, primitives, feet, 44 + 6 * MathF.Sin(tick * 0.3f), 7, colour * 0.5f);
        }

        foreach (var mote in _motes)
        {
            var colour = KiColour(mote.Owner.Character);
            var at = Screen(stage, cameraX, cameraY, mote.X, mote.Y);
            float fade = 1f - mote.Age / (float)mote.Life;
            if (mote.Bolt)
            {
                // a jagged crackle of lightning
                var from = at;
                for (int i = 0; i < 4; i++)
                {
                    var to = from + new Vector2((_random.NextSingle() - 0.5f) * 10, mote.Size / 4);
                    primitives.Line(batch, from, to, Color.White * fade, 1.2f);
                    primitives.Line(batch, from, to, colour * fade, 2.4f);
                    from = to;
                }
                continue;
            }
            primitives.Dot(batch, at, mote.Size * 1.8f, colour * (0.35f * fade), soft: true);
            primitives.Dot(batch, at, mote.Size * 0.6f, Color.White * (0.4f * fade), soft: true);
        }
    }

    // ---- ki: blasts and beams ---------------------------------------------------------------------

    public void DrawEnergy(SpriteBatch batch, Primitives primitives, Projectile projectile, Character owner,
        StageDefinition stage, float cameraX, float cameraY, long tick, bool glow)
    {
        if (projectile.Definition.Energy is not { } energy)
            return;

        var colour = new Color(energy.R, energy.G, energy.B);
        float size = energy.Size * projectile.Scale.ToFloat();
        float wobble = 1f + 0.08f * MathF.Sin(tick * 1.3f + projectile.Age);
        var head = Screen(stage, cameraX, cameraY, projectile.X.ToFloat(), projectile.Y.ToFloat());

        if (energy.IsBeam)
        {
            var start = Screen(stage, cameraX, cameraY, projectile.StartX.ToFloat(), projectile.StartY.ToFloat());
            float thickness = size * 1.4f * wobble;
            if (glow)
            {
                primitives.Line(batch, start, head, colour * 0.35f, thickness * 2.2f);
                primitives.Line(batch, start, head, colour * 0.8f, thickness);
                primitives.Line(batch, start, head, Color.White * 0.9f, thickness * 0.4f);
                primitives.Dot(batch, start, size * 1.6f, colour * 0.6f, soft: true);
            }
            else
            {
                primitives.Line(batch, start, head, colour * 0.9f, thickness * 0.8f);
            }
        }

        if (glow)
        {
            primitives.Dot(batch, head, size * 2.6f * wobble, colour * 0.4f, soft: true);
            primitives.Dot(batch, head, size * 1.4f * wobble, colour * 0.9f, soft: true);
            primitives.Dot(batch, head, size * 0.7f, Color.White, soft: true);
            // a tail of sparks behind it
            for (int i = 1; i <= 4; i++)
            {
                var trail = head - new Vector2(projectile.Facing * i * size * 0.6f, MathF.Sin(tick * 0.7f + i) * 2);
                primitives.Dot(batch, trail, size * (1.1f - i * 0.2f), colour * (0.3f - i * 0.05f), soft: true);
            }
        }
        else
        {
            primitives.Dot(batch, head, size * wobble, colour);
            primitives.Dot(batch, head, size * 0.55f, Color.White);
        }
    }

    // ---- cinematics ---------------------------------------------------------------------------------

    // over the arena, under the fighters: darkness and speed lines
    public void DrawBackdrop(SpriteBatch batch, Primitives primitives, StageDefinition stage, float cameraX, float cameraY, long tick)
    {
        if (_dark > 0.01f)
            primitives.Rect(batch, 0, 0, WorldView.Width, WorldView.Height, new Color(10, 2, 3) * _dark);

        if (_speedLines && InCinematic)
        {
            var centre = Screen(stage, cameraX, cameraY, Focus.X, Focus.Y);
            var rng = new Random((int)(tick / 2));
            for (int i = 0; i < 40; i++)
            {
                float angle = rng.NextSingle() * MathF.Tau;
                float inner = 60 + rng.NextSingle() * 40;
                var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                primitives.Line(batch, centre + dir * inner, centre + dir * 400, new Color(150, 20, 20) * 0.35f, 1 + rng.NextSingle() * 2);
            }
        }
    }

    // additive, over everything in the world: the energy burst and the slam's shockwave
    public void DrawWorldGlows(SpriteBatch batch, Primitives primitives, StageDefinition stage, float cameraX, float cameraY)
    {
        if (_energy > 0)
        {
            float t = 1f - _energy / 34f;
            var at = Screen(stage, cameraX, cameraY, _energyAt.X, _energyAt.Y);
            primitives.Dot(batch, at, 30 + 120 * t, Color.White * (0.5f * (1 - t)), soft: true);
            primitives.Dot(batch, at, 20 + 60 * t, ForgeColours.Ember * (0.8f * (1 - t)), soft: true);
        }
        if (_slam > 0)
        {
            float t = 1f - _slam / 24f;
            var floor = Screen(stage, cameraX, cameraY, Focus.X, 0);
            DrawEllipse(batch, primitives, floor, 20 + 160 * t, 6 + 14 * t, ForgeColours.Ember * (1 - t));
        }
    }

    // where the camera's looking, as a part of the world target to stretch over the screen
    public Rectangle SourceRect(Rectangle target, Matrix transform, StageDefinition stage, float cameraX, float cameraY)
    {
        if (Zoom <= 1.001f)
            return target;
        var focus = Vector2.Transform(Screen(stage, cameraX, cameraY, Focus.X, Focus.Y), transform);
        int width = (int)(target.Width / Zoom), height = (int)(target.Height / Zoom);
        int x = Math.Clamp((int)(focus.X - width / 2f), 0, target.Width - width);
        int y = Math.Clamp((int)(focus.Y - height * 0.55f), 0, target.Height - height);
        return new Rectangle(x, y, width, height);
    }

    private static readonly BlendState Invert = new()
    {
        // white drawn over the screen like this flips every colour: an impact frame
        ColorSourceBlend = Blend.InverseDestinationColor,
        ColorDestinationBlend = Blend.Zero,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    private static readonly BlendState Multiply = new()
    {
        ColorSourceBlend = Blend.Zero,
        ColorDestinationBlend = Blend.SourceColor,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    // over the whole picture, once it's on screen
    public void DrawScreen(SpriteBatch batch, Primitives primitives, Rectangle area)
    {
        if (_impact > 0)
        {
            batch.Begin(blendState: Invert);
            batch.Draw(primitives.Pixel, area, Color.White);
            batch.End();
        }
        if (_xray > 0)
        {
            // the picture goes blood red for a moment
            float t = _xray / 30f;
            batch.Begin(blendState: Multiply);
            batch.Draw(primitives.Pixel, area, Color.Lerp(Color.White, new Color(255, 40, 40), Math.Min(1f, t * 1.4f)));
            batch.End();
        }
        if (_flash > 0)
        {
            batch.Begin(blendState: BlendState.Additive);
            batch.Draw(primitives.Pixel, area, Color.White * (_flash / 8f));
            batch.End();
        }
    }

    // on the canvas, after the HUD: the black bars and the big comic shout
    public void DrawCanvas(SpriteBatch batch, ComicUi comic, BitmapFont big, Matrix canvas, long tick)
    {
        float w = CherryForgeGame.CanvasWidth, h = CherryForgeGame.CanvasHeight;
        if (Letterbox < 0.01f && _shoutTime == 0 && _xray == 0)
            return;

        batch.End();
        comic.Begin(canvas);
        float bar = 78 * Letterbox;
        if (bar > 0.5f)
        {
            comic.Quad(new(0, 0), new(w, 0), new(w, bar), new(0, bar), Color.Black);
            comic.Quad(new(0, h - bar), new(w, h - bar), new(w, h), new(0, h), Color.Black);
            comic.Quad(new(0, bar), new(w, bar), new(w, bar + 3), new(0, bar + 3), new Color(140, 10, 14));
            comic.Quad(new(0, h - bar - 3), new(w, h - bar - 3), new(w, h - bar), new(0, h - bar), new Color(140, 10, 14));
        }
        if (_shoutTime > 0)
        {
            float pop = 1f + Math.Max(0, _shoutTime - 28) * 0.08f;
            comic.Burst(new Vector2(w * 0.72f, h * 0.3f), 70 * pop, 110 * pop, 12, tick * 0.02f, new Color(150, 12, 16), border: 5);
        }
        if (_xray > 0)
            DrawCrack(comic, new Vector2(w * 0.5f, h * 0.42f), _xray / 30f, tick);
        comic.Flush();
        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: canvas);

        if (_shoutTime > 0)
        {
            float pop = 1f + Math.Max(0, _shoutTime - 28) * 0.08f;
            ComicText.Extruded(batch, big, _shout, new Vector2(w * 0.72f, h * 0.3f), Color.White, new Color(60, 0, 4), 0.6f * pop, depth: 5, ink: 3);
        }
    }

    // the X-ray: a bone, cracking
    private static void DrawCrack(ComicUi comic, Vector2 centre, float t, long tick)
    {
        var bone = new Color(235, 225, 205) * Math.Min(1f, t * 2);
        float len = 150;
        var a = centre - new Vector2(len, 18);
        var b = centre + new Vector2(len, 18);
        comic.Quad(a + new Vector2(0, -12), centre + new Vector2(-6, -14), centre + new Vector2(-6, 10), a + new Vector2(0, 12), bone);
        comic.Quad(centre + new Vector2(6, -10), b + new Vector2(0, -12), b + new Vector2(0, 12), centre + new Vector2(6, 14), bone);
        comic.Dot(a, 20, bone, 16);
        comic.Dot(b, 20, bone, 16);
        // the break: a jagged black split through the middle
        var rng = new Random(9);
        var from = centre + new Vector2(0, -28);
        for (int i = 0; i < 6; i++)
        {
            var to = from + new Vector2((rng.NextSingle() - 0.5f) * 16, 10);
            comic.Quad(from + new Vector2(-2, 0), from + new Vector2(2, 0), to + new Vector2(2, 0), to + new Vector2(-2, 0), ComicUi.Ink);
            from = to;
        }
    }

    // ---- helpers ------------------------------------------------------------------------------------

    private static Vector2 Screen(StageDefinition stage, float cameraX, float cameraY, float x, float y) =>
        new(stage.LocalWidth / 2f + x - cameraX, stage.ZOffset + y - cameraY);

    private static void DrawEllipse(SpriteBatch batch, Primitives primitives, Vector2 centre, float rx, float ry, Color colour)
    {
        var texture = primitives.SoftCircle;
        batch.Draw(texture, centre, null, colour, 0f, new Vector2(texture.Width / 2f, texture.Height / 2f),
            new Vector2(rx * 2 / texture.Width, ry * 2 / texture.Height), SpriteEffects.None, 0f);
    }
}
