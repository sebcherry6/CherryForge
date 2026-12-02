using CherryForge.Branding;
using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// The opening: "WebCherry presents", then the CherryForge title slamming in over rising embers.
// Enter (or A/Start) skips the studio card, and on the title it goes to the menu.
public sealed class IntroScreen : IScreen
{
    // timings in ticks (60 a second)
    private const int StudioEnd = 150;   // studio card fades in, holds, fades out
    private const int Fade = 30;
    private const int SlamTime = 10;     // how long the title takes to land
    private const int PromptStart = StudioEnd + 120;

    private const string Title = "CHERRYFORGE";
    private const string Tagline = "FORGED IN FIRE. PROVEN IN COMBAT.";

    private readonly CherryForgeGame _game;
    private readonly Assets _assets;
    private readonly List<Ember> _embers = new();
    private readonly Random _random = new(2096);
    private int _tick;

    public IntroScreen(CherryForgeGame game)
    {
        _game = game;
        _assets = game.Assets;
    }

    public void Update(InputState input)
    {
        if (input.Confirm || input.Back)
        {
            if (_tick < StudioEnd)
                _tick = StudioEnd - 1; // straight to the title
            else
            {
                _game.ShowMainMenu();
                return;
            }
        }

        _tick++;

        // the title lands with a thud
        if (_tick == StudioEnd)
            _assets.Sounds.Play("hit_heavy", 0.7f);

        if (_tick >= StudioEnd)
            UpdateEmbers();
    }

    private void UpdateEmbers()
    {
        // a couple of new embers every tick from the bottom of the screen
        for (int i = 0; i < 2; i++)
        {
            _embers.Add(new Ember
            {
                X = _random.NextSingle() * CherryForgeGame.CanvasWidth,
                Y = CherryForgeGame.CanvasHeight + 10,
                Speed = 0.8f + _random.NextSingle() * 2.2f,
                Size = 1.5f + _random.NextSingle() * 3f,
                Drift = _random.NextSingle() * MathF.Tau,
                Life = 1f
            });
        }

        for (int i = _embers.Count - 1; i >= 0; i--)
        {
            var ember = _embers[i];
            ember.Y -= ember.Speed;
            ember.X += MathF.Sin(ember.Drift + ember.Y / 60f) * 0.6f;
            ember.Life -= 0.004f + ember.Speed * 0.001f;

            if (ember.Life <= 0 || ember.Y < -10)
                _embers.RemoveAt(i);
            else
                _embers[i] = ember;
        }
    }

    public void Draw(SpriteBatch batch)
    {
        var device = _game.GraphicsDevice;
        device.SetRenderTarget(null);
        device.Clear(Color.Black);

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: _game.CanvasTransform());
        if (_tick < StudioEnd)
            DrawStudioCard(batch);
        else
            DrawTitle(batch);
        batch.End();
    }

    // "WebCherry presents" - the one place the studio's own colours are used
    private void DrawStudioCard(SpriteBatch batch)
    {
        var primitives = _assets.Primitives;
        float centreX = CherryForgeGame.CanvasWidth / 2f;

        primitives.Rect(batch, 0, 0, CherryForgeGame.CanvasWidth, CherryForgeGame.CanvasHeight, BrandColours.Background);
        BrandLogo.Draw(batch, primitives, new Vector2(centreX, 290), 90);
        _assets.BigFont.DrawCentred(batch, "WEBCHERRY", new Vector2(centreX, 400), BrandColours.Text, 0.6f);
        _assets.SmallFont.DrawCentred(batch, "presents", new Vector2(centreX, 452), BrandColours.Text * 0.6f);

        // fade in at the start, out at the end
        float visible = Math.Min(Math.Min(_tick, StudioEnd - _tick) / (float)Fade, 1f);
        DrawBlack(batch, 1f - visible);
    }

    private void DrawTitle(SpriteBatch batch)
    {
        var primitives = _assets.Primitives;
        int time = _tick - StudioEnd;
        float centreX = CherryForgeGame.CanvasWidth / 2f;

        primitives.Rect(batch, 0, 0, CherryForgeGame.CanvasWidth, CherryForgeGame.CanvasHeight, ForgeColours.Obsidian);

        // a low furnace glow along the bottom
        for (int i = 0; i < 6; i++)
            primitives.Dot(batch, new Vector2(80 + i * 160, CherryForgeGame.CanvasHeight + 40), 260, ForgeColours.Molten * 0.10f, soft: true);

        foreach (var ember in _embers)
        {
            var colour = ember.Life > 0.6f ? ForgeColours.Ember : ForgeColours.Molten;
            primitives.Dot(batch, new Vector2(ember.X, ember.Y), ember.Size * 3, colour * (ember.Life * 0.25f), soft: true);
            primitives.Dot(batch, new Vector2(ember.X, ember.Y), ember.Size, colour * ember.Life, soft: true);
        }

        // the title starts big and lands at full size, shaking the screen for a moment
        float landing = Math.Min(time / (float)SlamTime, 1f);
        float scale = 1.05f + (1f - landing) * 0.5f;
        var shake = time < SlamTime + 8 ? new Vector2(_random.Next(-3, 4), _random.Next(-3, 4)) : Vector2.Zero;
        var titleCentre = new Vector2(centreX, 300) + shake;

        var big = _assets.BigFont;
        big.DrawCentred(batch, Title, titleCentre + new Vector2(5, 5), ForgeColours.Molten * 0.8f, scale);
        big.DrawCentred(batch, Title, titleCentre, ForgeColours.Steel, scale);

        // a molten line grows out from the middle once it has landed
        float titleWidth = big.Measure(Title, 1.05f).X;
        float grown = Math.Clamp((time - SlamTime) / 40f, 0f, 1f);
        float lineWidth = titleWidth * grown;
        primitives.Rect(batch, centreX - lineWidth / 2, 352, lineWidth, 4, ForgeColours.Molten);
        primitives.Dot(batch, new Vector2(centreX, 354), lineWidth * 0.35f, ForgeColours.Molten * 0.2f, soft: true);

        float taglineAlpha = Math.Clamp((time - 50) / 40f, 0f, 1f);
        _assets.SmallFont.DrawCentred(batch, Tagline, new Vector2(centreX, 392), ForgeColours.Steel * (0.8f * taglineAlpha), 1.05f);

        // blinking prompt
        if (_tick >= PromptStart && (_tick / 30) % 2 == 0)
            _assets.SmallFont.DrawCentred(batch, "PRESS ENTER", new Vector2(centreX, 560), ForgeColours.Ember, 0.9f);

        _assets.SmallFont.DrawCentred(batch, "WebCherry presents", new Vector2(centreX, CherryForgeGame.CanvasHeight - 40),
            ForgeColours.Steel * 0.35f, 0.7f);

        // fade up from black
        DrawBlack(batch, 1f - Math.Min(time / (float)Fade, 1f));
    }

    private void DrawBlack(SpriteBatch batch, float amount)
    {
        if (amount > 0)
            _assets.Primitives.Rect(batch, 0, 0, CherryForgeGame.CanvasWidth, CherryForgeGame.CanvasHeight, Color.Black * amount);
    }

    private struct Ember
    {
        public float X, Y, Speed, Size, Drift, Life;
    }
}
