using CherryForge.Core.Credits;
using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// The credits, rolling up the screen over a few embers. Hold Enter to speed them up, Esc to skip.
// The closing line stops in the middle of the screen and waits a moment before moving on.
public sealed class CreditsScreen : IScreen
{
    private const float Speed = 0.9f;      // pixels per tick
    private const float FastSpeed = 6f;    // while Enter is held
    private const int HoldTicks = 300;     // how long the closing line waits on its own

    private readonly CherryForgeGame _game;
    private readonly Assets _assets;
    private readonly IReadOnlyList<CreditLine> _roll;
    private readonly float[] _top;         // where each line sits, measured from the top of the roll
    private readonly float _stopAt;        // scroll position where the last line is in the middle
    private readonly Action _done;
    private readonly (float X, float Y, float Speed, float Size)[] _embers;

    private float _scroll;
    private int _held;
    private int _time;
    private bool _ended;

    public CreditsScreen(CherryForgeGame game, Action done)
    {
        _game = game;
        _assets = game.Assets;
        _done = done;

        var cast = _assets.Roster
            .Where(entry => entry.Character != null)
            .Select(entry => entry.Character!.Profile)
            .Select(profile => (profile.ForgeName, profile.RealName));
        _roll = _assets.Credits?.Roll(cast) ?? new[] { new CreditLine(CreditKind.Title, "CHERRYFORGE") };

        _top = new float[_roll.Count];
        float y = 0;
        for (int i = 0; i < _roll.Count; i++)
        {
            // headings get a bit of room above them so the sections read as blocks
            if (_roll[i].Kind == CreditKind.Heading)
                y += 16;
            _top[i] = y;
            y += Height(_roll[i].Kind);
        }
        _stopAt = _top[^1] + Height(_roll[^1].Kind) / 2 + CherryForgeGame.CanvasHeight / 2f;

        var random = new Random(7);
        _embers = Enumerable.Range(0, 70)
            .Select(_ => ((float)random.NextDouble() * CherryForgeGame.CanvasWidth,
                (float)random.NextDouble() * CherryForgeGame.CanvasHeight,
                0.3f + (float)random.NextDouble() * 0.9f,
                1f + (float)random.NextDouble() * 2.5f))
            .ToArray();
    }

    private static float Height(CreditKind kind) => kind switch
    {
        CreditKind.Title => 90,
        CreditKind.Heading => 44,
        CreditKind.Line => 34,
        _ => 60
    };

    private bool Stopped => _scroll >= _stopAt;

    public void Update(InputState input)
    {
        _time++;
        var p1 = MenuInput.ForPlayer(input, 1);
        if (input.Back || p1.Back)
        {
            Finish();
            return;
        }

        bool fast = input.Keyboard.IsKeyDown(Microsoft.Xna.Framework.Input.Keys.Enter);
        if (!Stopped)
        {
            _scroll = Math.Min(_stopAt, _scroll + (fast ? FastSpeed : Speed));
            return;
        }

        // at the end: wait for Enter, or move on by itself after a while
        _held++;
        if (_held > HoldTicks || (_held > 30 && (input.Confirm || p1.Confirm)))
            Finish();
    }

    private void Finish()
    {
        if (_ended)
            return;
        _ended = true;
        _done();
    }

    public void Draw(SpriteBatch batch)
    {
        var device = _game.GraphicsDevice;
        device.SetRenderTarget(null);
        device.Clear(Color.Black);

        float w = CherryForgeGame.CanvasWidth, h = CherryForgeGame.CanvasHeight;
        float centreX = w / 2f;
        var small = _assets.SmallFont;
        var big = _assets.BigFont;
        var primitives = _assets.Primitives;

        batch.Begin(samplerState: SamplerState.LinearClamp, blendState: BlendState.Additive, transformMatrix: _game.CanvasTransform());
        foreach (var (x, y, speed, size) in _embers)
        {
            // drifting up and wrapping round, flickering a little
            float ey = ((y - _time * speed) % h + h) % h;
            float ex = x + MathF.Sin((_time + y) * 0.01f) * 12;
            float flicker = 0.5f + 0.5f * MathF.Sin(_time * 0.07f + x);
            primitives.Dot(batch, new Vector2(ex, ey), size * 3, ForgeColours.Molten * (0.12f + 0.1f * flicker), soft: true);
            primitives.Dot(batch, new Vector2(ex, ey), size * 0.6f, ForgeColours.Ember * (0.4f + 0.4f * flicker));
        }
        batch.End();

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: _game.CanvasTransform());
        for (int i = 0; i < _roll.Count; i++)
        {
            float y = h + _top[i] - _scroll;
            if (y < -100 || y > h + 20)
                continue;

            // lines fade in at the bottom and out at the top
            float fade = Math.Clamp(Math.Min(y / 120f, (h - y) / 120f), 0f, 1f);
            var line = _roll[i];
            switch (line.Kind)
            {
                case CreditKind.Title:
                    big.DrawCentred(batch, line.Text, new Vector2(centreX + 3, y + 3), ForgeColours.Molten * fade, 0.7f);
                    big.DrawCentred(batch, line.Text, new Vector2(centreX, y), ForgeColours.Steel * fade, 0.7f);
                    break;
                case CreditKind.Heading:
                    small.DrawCentred(batch, line.Text, new Vector2(centreX, y), ForgeColours.Ember * fade, 0.8f);
                    break;
                case CreditKind.Line:
                    small.DrawCentred(batch, line.Text, new Vector2(centreX, y), ForgeColours.Steel * 0.9f * fade, 0.95f);
                    break;
            }
        }

        var hint = Stopped ? "Enter" : "Hold Enter to speed up   Esc skip";
        small.DrawCentred(batch, hint, new Vector2(centreX, h - 30), ForgeColours.Steel * 0.3f, 0.7f);
        batch.End();
    }
}
