using CherryForge.Core.Story;
using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// A story scene: an optional title card ("PROLOGUE"), then illustrated panels, each with a line of
// dialogue or narration typed out along the bottom. Enter finishes the line, then moves on.
// Esc skips the rest of the scene.
public sealed class SceneScreen : IScreen
{
    private const float LettersPerTick = 1.6f;
    private const int FadeTicks = 18;

    private readonly CherryForgeGame _game;
    private readonly Assets _assets;
    private readonly IReadOnlyList<ScenePanel> _panels;
    private readonly (string Title, string Subtitle)? _card;
    private readonly Action _done;

    private int _index;     // -1 = the title card
    private int _time;
    private bool _ended;

    public SceneScreen(CherryForgeGame game, IReadOnlyList<ScenePanel> panels, (string Title, string Subtitle)? card, Action done)
    {
        _game = game;
        _assets = game.Assets;
        _panels = panels;
        _card = card;
        _done = done;
        _index = card != null ? -1 : 0;
    }

    private bool OnCard => _index < 0;
    private ScenePanel? Panel => _index >= 0 && _index < _panels.Count ? _panels[_index] : null;
    private int LettersShown => (int)(_time * LettersPerTick);
    private bool LineComplete => Panel == null || LettersShown >= Panel.Text.Length;

    public void Update(InputState input)
    {
        // nothing to show at all - move straight on
        if (!OnCard && Panel == null)
        {
            Finish();
            return;
        }

        _time++;
        var p1 = MenuInput.ForPlayer(input, 1);

        if (input.Back || p1.Back)
        {
            Finish();
            return;
        }

        if (input.Confirm || p1.Confirm)
        {
            if (OnCard && _time < 20)
                return; // don't skip the title card by accident
            if (!OnCard && !LineComplete)
            {
                _time = (int)MathF.Ceiling(Panel!.Text.Length / LettersPerTick); // show the whole line
                return;
            }
            Next();
        }

        // a title card moves on by itself after a few seconds
        if (OnCard && _time > 200)
            Next();
    }

    private void Next()
    {
        var previousImage = Panel?.Image;
        _index++;
        if (_index >= _panels.Count)
        {
            Finish();
            return;
        }

        // same picture as the last panel: keep it up and just change the words
        _time = Panel!.Image == previousImage ? FadeTicks : 0;
    }

    // only once - whatever comes next may replace this screen straight away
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

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: _game.CanvasTransform());
        if (OnCard)
            DrawCard(batch);
        else if (Panel != null)
            DrawPanel(batch, Panel);
        batch.End();
    }

    private void DrawCard(SpriteBatch batch)
    {
        var (title, subtitle) = _card!.Value;
        float fade = Math.Min(1f, _time / 30f);
        float centreX = CherryForgeGame.CanvasWidth / 2f;

        _assets.BigFont.DrawCentred(batch, title, new Vector2(centreX, 320), ForgeColours.Steel * fade, 0.9f);
        float line = 360 * Math.Min(1f, _time / 50f);
        _assets.Primitives.Rect(batch, centreX - line / 2, 368, line, 3, ForgeColours.Molten * fade);
        _assets.SmallFont.DrawCentred(batch, subtitle, new Vector2(centreX, 400), ForgeColours.Ember * fade, 1.1f);

        if (_time > 40)
            _assets.SmallFont.DrawCentred(batch, "Enter", new Vector2(centreX, CherryForgeGame.CanvasHeight - 40),
                ForgeColours.Steel * 0.35f, 0.72f);
    }

    private void DrawPanel(SpriteBatch batch, ScenePanel panel)
    {
        float w = CherryForgeGame.CanvasWidth, h = CherryForgeGame.CanvasHeight;
        float fade = Math.Min(1f, _time / (float)FadeTicks);

        // the picture fills the screen and pushes in very slowly
        var image = panel.Image.Length > 0 ? _assets.Sprites.GetImage(panel.Image) : null;
        if (image != null)
        {
            float zoom = 1f + Math.Min(_time, 600) * 0.00008f;
            float scale = Math.Max(w / image.Width, h / image.Height) * zoom;
            batch.Draw(image, new Vector2(w / 2, h / 2), null, Color.White * fade, 0f,
                new Vector2(image.Width / 2f, image.Height / 2f), scale, SpriteEffects.None, 0f);
        }

        // a dark band along the bottom for the words
        var primitives = _assets.Primitives;
        for (int i = 0; i < 10; i++)
            primitives.Rect(batch, 0, h - 230 + i * 14, w, 14, Color.Black * (0.1f + i * 0.08f));
        primitives.Rect(batch, 0, h - 90, w, 90, Color.Black * 0.85f);

        var small = _assets.SmallFont;
        float y = h - 160;
        if (panel.Speaker.Length > 0)
        {
            small.Draw(batch, panel.Speaker, new Vector2(120, y), ForgeColours.Molten, 0.95f);
            y += 34;
        }

        var shown = panel.Text[..Math.Min(panel.Text.Length, LettersShown)];
        // narration is a little quieter than people talking
        var colour = panel.Speaker.Length > 0 ? ForgeColours.Steel : ForgeColours.Steel * 0.8f;
        foreach (var line in TextWrap.Lines(small, shown, w - 240, 1f))
        {
            small.Draw(batch, line, new Vector2(120, y), colour, 1f);
            y += 30;
        }

        if (LineComplete && (_time / 30) % 2 == 0)
            small.DrawRightAligned(batch, "Enter >", new Vector2(w - 60, h - 44), ForgeColours.Ember * 0.8f, 0.8f);
        small.Draw(batch, "Esc skip", new Vector2(60, h - 44), ForgeColours.Steel * 0.3f, 0.7f);
    }
}
