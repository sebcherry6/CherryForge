using CherryForge.Branding;
using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// The opening. First the studio card: the WebCherry cherry beating like a heart in the dark, two thumps,
// then it bleeds and a slash wipes it away. Then the title page: CHERRYFORGE slams down hard enough to
// crack the screen, blood runs off the letters, smoke and ash drift through, and now and then a flash of
// lightning shows the claw marks behind it. Enter (or A/Start) skips the card, and on the title it goes to
// the menu. Any direction on the title slashes it again, for the fun of it.
public sealed class IntroScreen : IScreen
{
    // timings in ticks (60 a second)
    private const int StudioEnd = 200;
    private const int Fade = 24;
    private const int SlamTime = 8;      // how long the title takes to land
    private const int PromptStart = StudioEnd + 110;
    private const int FirstBeat = 40, SecondBeat = 62, BleedStart = 80, WipeStart = 165;

    private const string Title = "CHERRYFORGE";
    private const string Tagline = "FORGED IN FIRE. PROVEN IN COMBAT.";

    private static readonly Color Bone = new(226, 214, 196);

    private readonly CherryForgeGame _game;
    private readonly Assets _assets;
    private readonly List<Mote> _motes = new();
    private readonly List<Drop> _drops = new();
    private readonly List<Vector3> _splats = new();   // x, y, size of drops that have hit the floor
    private readonly BloodTitle _blood;
    private const float TitleScale = 1.05f;
    private const int BloodTime = 200;                // ticks for the blood to finish running down
    private readonly Random _random = new(2096);
    private int _tick;
    private int _slash;        // ticks left on a slash across the title
    private int _lightning;    // ticks left on a lightning flash
    private int _shake;

    public IntroScreen(CherryForgeGame game)
    {
        _game = game;
        _assets = game.Assets;
        _blood = new BloodTitle(game.GraphicsDevice, _assets.BigFont, Title, TitleScale);
    }

    public void Update(InputState input)
    {
        if (input.Confirm || input.Back)
        {
            if (_tick < StudioEnd)
                _tick = StudioEnd - 1; // straight to the title
            else
            {
                _assets.Sounds.Play("hit_heavy", 0.8f, -0.4f);
                _game.ShowMainMenu();
                return;
            }
        }

        _tick++;
        if (_tick == FirstBeat || _tick == SecondBeat)
            _assets.Sounds.Play("hit_heavy", _tick == FirstBeat ? 0.45f : 0.6f, -0.8f);
        if (_tick == WipeStart)
            _assets.Sounds.Play("swing", 0.8f, -0.3f);

        if (_tick == StudioEnd)
        {
            // the title lands with a thud and cracks the screen
            _assets.Sounds.Play("hit_heavy", 0.9f, -0.5f);
            _assets.Sounds.Play("ko", 0.5f, -0.3f);
            _shake = 18;
            _lightning = 6;
        }

        if (_tick >= StudioEnd)
        {
            if (input.MenuLeft || input.MenuRight || input.MenuUp || input.MenuDown)
            {
                _slash = 16;
                _shake = Math.Max(_shake, 6);
                _assets.Sounds.Play("swing", 0.7f, (float)(_random.NextDouble() * 0.4 - 0.2));
            }
            if (_random.Next(420) == 0)
            {
                _lightning = 8;
                _assets.Sounds.Play("hit_heavy", 0.25f, -0.9f);
            }
            UpdateMotes();
            UpdateDrops();
        }

        if (_slash > 0) _slash--;
        if (_lightning > 0) _lightning--;
        if (_shake > 0) _shake--;
    }

    private void UpdateMotes()
    {
        // embers and ash rising, smoke rolling along low down
        for (int i = 0; i < 2; i++)
        {
            bool ash = _random.Next(3) == 0;
            _motes.Add(new Mote
            {
                X = _random.NextSingle() * CherryForgeGame.CanvasWidth,
                Y = CherryForgeGame.CanvasHeight + 10,
                Speed = ash ? 0.4f + _random.NextSingle() : 0.8f + _random.NextSingle() * 2.2f,
                Size = ash ? 1 + _random.NextSingle() * 2 : 1.5f + _random.NextSingle() * 3f,
                Drift = _random.NextSingle() * MathF.Tau,
                Life = 1f,
                Ash = ash
            });
        }
        if (_tick % 6 == 0)
        {
            _motes.Add(new Mote
            {
                X = -120, Y = CherryForgeGame.CanvasHeight - 40 - _random.NextSingle() * 160,
                Speed = 0.6f + _random.NextSingle() * 0.8f, Size = 90 + _random.NextSingle() * 90,
                Life = 1f, Smoke = true
            });
        }

        for (int i = _motes.Count - 1; i >= 0; i--)
        {
            var mote = _motes[i];
            if (mote.Smoke)
            {
                mote.X += mote.Speed;
                mote.Life -= 0.0025f;
            }
            else
            {
                mote.Y -= mote.Speed;
                mote.X += MathF.Sin(mote.Drift + mote.Y / 60f) * 0.6f;
                mote.Life -= 0.004f + mote.Speed * 0.001f;
            }

            if (mote.Life <= 0 || mote.Y < -10 || mote.X > CherryForgeGame.CanvasWidth + 200)
                _motes.RemoveAt(i);
            else
                _motes[i] = mote;
        }
    }

    // once a drip has reached its end, drops gather on it and fall, and splash on the floor
    private void UpdateDrops()
    {
        float grown = BloodGrown();
        var centre = TitleCentre;
        foreach (var (tip, arrives, width) in _blood.Drips)
        {
            if (grown < arrives || _random.Next(90) != 0)
                continue;
            var at = _blood.TipOnCanvas(tip, centre);
            _drops.Add(new Drop { X = at.X, Y = at.Y, Size = width * 0.55f, Speed = 0.5f });
        }

        float floor = CherryForgeGame.CanvasHeight - 70;
        for (int i = _drops.Count - 1; i >= 0; i--)
        {
            var drop = _drops[i];
            drop.Speed += 0.35f;
            drop.Y += drop.Speed;
            if (drop.Y >= floor + _random.Next(20))
            {
                _splats.Add(new Vector3(drop.X, drop.Y, drop.Size));
                if (_splats.Count > 60)
                    _splats.RemoveAt(0);
                _drops.RemoveAt(i);
                continue;
            }
            _drops[i] = drop;
        }
    }

    private static readonly Vector2 TitleCentre = new(CherryForgeGame.CanvasWidth / 2f, 290);

    private float BloodGrown() => Math.Clamp((_tick - StudioEnd - SlamTime - 6) / (float)BloodTime, 0f, 1f);

    public void Draw(SpriteBatch batch)
    {
        var device = _game.GraphicsDevice;
        device.SetRenderTarget(null);
        device.Clear(Color.Black);

        if (_tick < StudioEnd)
            DrawStudioCard(batch);
        else
            DrawTitle(batch);
    }

    // "WebCherry presents": the cherry in the studio's own crimson, beating in the dark
    private void DrawStudioCard(SpriteBatch batch)
    {
        var primitives = _assets.Primitives;
        var comic = _assets.Comic;
        var canvas = _game.CanvasTransform();
        float w = CherryForgeGame.CanvasWidth, h = CherryForgeGame.CanvasHeight;
        float centreX = w / 2f;

        // two heartbeats: the cherry swells and the dark around it pulses red
        float beat = Thump(_tick - FirstBeat) + Thump(_tick - SecondBeat) * 1.3f;
        float size = 90 * (1f + beat * 0.12f);

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: canvas);
        primitives.Rect(batch, 0, 0, w, h, new Color(6, 3, 4));
        primitives.Dot(batch, new Vector2(centreX, 290), 260 + beat * 80, BrandColours.PrimaryAccent * (0.10f + beat * 0.25f), soft: true);
        BrandLogo.Draw(batch, primitives, new Vector2(centreX, 290), size);

        // after the second beat it bleeds: a drip runs down from the cherry
        if (_tick > BleedStart)
        {
            float run = Math.Min(170f, (_tick - BleedStart) * 1.6f);
            primitives.Rect(batch, centreX + 8, 330, 5, run, new Color(120, 6, 14));
            primitives.Dot(batch, new Vector2(centreX + 10.5f, 330 + run), 6, new Color(140, 8, 16));
        }

        float letters = Math.Clamp((_tick - 20) / 20f, 0f, 1f);
        bool flicker = _tick < 60 && _random.Next(5) == 0;
        _assets.BrandFont.DrawCentred(batch, "WEBCHERRY", new Vector2(centreX, 410), Bone * (flicker ? 0.3f : letters), 0.6f);
        _assets.BrandSmallFont.DrawCentred(batch, "presents", new Vector2(centreX, 460), Bone * (0.5f * letters));
        batch.End();

        // a slash rips across and takes it all away
        if (_tick > WipeStart)
        {
            float t = Math.Min(1f, (_tick - WipeStart) / 14f);
            comic.Begin(canvas);
            comic.Quad(new Vector2(-100, h * (1 - t) - 40), new Vector2(w * t * 1.3f, -40), new Vector2(w * t * 1.3f + 60, -40),
                new Vector2(-100, h * (1 - t) + 20), new Color(170, 10, 18));
            comic.Quad(new Vector2(-100, h * (1 - t) + 20), new Vector2(w * t * 1.3f + 60, -40), new Vector2(w + 200, -40),
                new Vector2(w + 200, h + 40), Color.Black * Math.Min(1f, t * 1.4f));
            comic.Flush();
        }

        // fade in at the start
        float visible = Math.Min(_tick / (float)Fade, 1f);
        if (visible < 1)
        {
            batch.Begin(transformMatrix: canvas);
            primitives.Rect(batch, 0, 0, w, h, Color.Black * (1f - visible));
            batch.End();
        }
    }

    // a heartbeat's swell: up fast, down slower
    private static float Thump(int t) => t < 0 || t > 18 ? 0f : t < 4 ? t / 4f : 1f - (t - 4) / 14f;

    private void DrawTitle(SpriteBatch batch)
    {
        var primitives = _assets.Primitives;
        var comic = _assets.Comic;
        var big = _assets.BigFont;
        var small = _assets.SmallFont;
        int time = _tick - StudioEnd;
        float w = CherryForgeGame.CanvasWidth, h = CherryForgeGame.CanvasHeight;
        float centreX = w / 2f;
        var shake = _shake > 0 ? new Vector2(_random.Next(-_shake, _shake + 1), _random.Next(-_shake, _shake + 1)) * 0.5f : Vector2.Zero;
        var canvas = Matrix.CreateTranslation(shake.X, shake.Y, 0) * _game.CanvasTransform();
        var titleCentre = TitleCentre;

        // ---- shapes: the dark, the claw marks, the cracks, the slash ----
        comic.Begin(canvas);
        comic.Quad(new(0, 0), new(w, 0), new(w, h), new(0, h), new Color(8, 5, 6));
        comic.Halftone(0, h - 260, w, 260, 14, 4.5f, 0.3f, new Color(120, 14, 10) * 0.16f);

        // three claw marks behind the title, only really seen when the lightning goes
        float lit = _lightning > 0 ? 0.5f + 0.5f * (_lightning / 8f) : 0.10f;
        for (int i = 0; i < 3; i++)
        {
            float x = centreX - 260 + i * 120;
            comic.Quad(new Vector2(x, 80), new Vector2(x + 26, 80), new Vector2(x + 230, 520), new Vector2(x + 200, 520),
                new Color(150, 12, 18) * lit);
        }

        // the screen cracks where the title landed
        if (time > SlamTime)
        {
            var rng = new Random(41);
            for (int i = 0; i < 9; i++)
            {
                float angle = rng.NextSingle() * MathF.Tau;
                var from = titleCentre + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * 60;
                for (int s = 0; s < 6; s++)
                {
                    angle += (rng.NextSingle() - 0.5f) * 0.8f;
                    var to = from + new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * (30 + rng.NextSingle() * 40);
                    var n = Vector2.Normalize(new Vector2(to.Y - from.Y, from.X - to.X)) * (2.2f - s * 0.3f);
                    comic.Quad(from - n, from + n, to + n * 0.6f, to - n * 0.6f, new Color(40, 30, 32) * 0.8f);
                    from = to;
                }
            }
        }

        // a slash across the title when you press a direction
        if (_slash > 0)
        {
            float t = 1f - _slash / 16f;
            var a = titleCentre + new Vector2(-420, 60);
            var b = titleCentre + new Vector2(420, -60);
            var tip = Vector2.Lerp(a, b, Math.Min(1f, t * 2));
            comic.Quad(a, tip, tip + new Vector2(0, 10), a + new Vector2(0, 4), new Color(220, 30, 30) * (1 - t));
        }

        // the prompt, in a torn red strip
        if (_tick >= PromptStart)
            comic.Panel(centreX - 150, 540, 300, 40, 14, new Color(70, 8, 12), border: 3, shadow: 6);
        comic.Flush();

        // ---- the rest: smoke, embers, blood, words ----
        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: canvas);
        foreach (var mote in _motes)
        {
            var at = new Vector2(mote.X, mote.Y);
            if (mote.Smoke)
                primitives.Dot(batch, at, mote.Size, new Color(30, 14, 14) * (mote.Life * 0.35f), soft: true);
            else if (mote.Ash)
                primitives.Dot(batch, at, mote.Size, new Color(90, 84, 80) * mote.Life, soft: true);
            else
            {
                var colour = mote.Life > 0.6f ? ForgeColours.Ember : ForgeColours.Molten;
                primitives.Dot(batch, at, mote.Size * 3, colour * (mote.Life * 0.22f), soft: true);
                primitives.Dot(batch, at, mote.Size, colour * mote.Life, soft: true);
            }
        }

        // pools where the drops have landed, under everything else
        foreach (var splat in _splats)
        {
            var at = new Vector2(splat.X, splat.Y);
            batch.Draw(primitives.Circle, at, null, new Color(70, 2, 8), 0f, new Vector2(primitives.Circle.Width / 2f),
                new Vector2(splat.Z * 3.2f, splat.Z * 0.8f) / primitives.Circle.Width * 2f, SpriteEffects.None, 0f);
        }

        // the title starts huge and lands at full size
        float landing = Math.Min(time / (float)SlamTime, 1f);
        float scale = TitleScale + (1f - landing) * 0.9f;
        ComicText.Extruded(batch, big, Title, titleCentre, Bone, new Color(110, 6, 12), scale, depth: 9, ink: 4);
        batch.End();

        // the blood poured over it, then the drops falling off it
        _blood.Draw(_game.GraphicsDevice, batch, canvas, titleCentre, BloodGrown());
        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: canvas);
        foreach (var drop in _drops)
        {
            var at = new Vector2(drop.X, drop.Y);
            float stretch = 1f + drop.Speed * 0.12f;
            batch.Draw(primitives.Circle, at, null, new Color(140, 6, 14), 0f, new Vector2(primitives.Circle.Width / 2f),
                new Vector2(drop.Size, drop.Size * stretch) / primitives.Circle.Width * 2f, SpriteEffects.None, 0f);
        }

        float taglineAlpha = Math.Clamp((time - 50) / 40f, 0f, 1f);
        ComicText.Inked(batch, small, Tagline, new Vector2(centreX, 410), Bone * (0.85f * taglineAlpha), 1.05f, 2);

        if (_tick >= PromptStart)
        {
            float pulse = 0.6f + 0.4f * MathF.Sin(_tick * 0.12f);
            ComicText.Inked(batch, small, "PRESS ENTER", new Vector2(centreX, 560), Color.Lerp(Bone, new Color(255, 80, 70), pulse), 1f, 2);
        }

        small.DrawCentred(batch, "WebCherry presents", new Vector2(centreX, h - 40), Bone * 0.3f, 0.7f);

        // lightning lights the whole page for a moment, and the landing flashes white
        if (_lightning > 0)
            primitives.Rect(batch, -20, -20, w + 40, h + 40, new Color(200, 190, 255) * (0.12f * _lightning / 8f));
        if (time < 5)
            primitives.Rect(batch, -20, -20, w + 40, h + 40, Color.White * (0.5f * (1 - time / 5f)));
        // fade up from black
        float dark = 1f - Math.Min(time / 10f, 1f);
        if (dark > 0)
            primitives.Rect(batch, -20, -20, w + 40, h + 40, Color.Black * dark);
        batch.End();
    }

    private struct Mote
    {
        public float X, Y, Speed, Size, Drift, Life;
        public bool Ash, Smoke;
    }

    private struct Drop
    {
        public float X, Y, Size, Speed;
    }
}
