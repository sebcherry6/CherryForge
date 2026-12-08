using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// Lost a story fight: try it again, or give up and go back to the main menu.
// The Survival Circuit uses it too, where trying again is a continue that costs half your score.
public sealed class DefeatScreen : IScreen
{
    private readonly CherryForgeGame _game;
    private readonly Action _retry;
    private readonly Action _quit;
    private readonly string _retryLabel;
    private int _time;

    public DefeatScreen(CherryForgeGame game, Action retry, Action quit, string retryLabel = "try again")
    {
        _game = game;
        _retry = retry;
        _quit = quit;
        _retryLabel = retryLabel;
    }

    public void Update(InputState input)
    {
        _time++;
        if (_time < 30)
            return;

        var p1 = MenuInput.ForPlayer(input, 1);
        if (input.Confirm || p1.Confirm)
            _retry();
        else if (input.Back || p1.Back)
            _quit();
    }

    public void Draw(SpriteBatch batch)
    {
        var device = _game.GraphicsDevice;
        var assets = _game.Assets;
        device.SetRenderTarget(null);
        device.Clear(Color.Black);

        float fade = Math.Min(1f, _time / 40f);
        float centreX = CherryForgeGame.CanvasWidth / 2f;

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: _game.CanvasTransform());
        assets.BigFont.DrawCentred(batch, "DEFEATED", new Vector2(centreX + 4, 314), ForgeColours.Molten * fade, 1f);
        assets.BigFont.DrawCentred(batch, "DEFEATED", new Vector2(centreX, 310), ForgeColours.Steel * fade, 1f);
        if (_time >= 30)
            assets.SmallFont.DrawCentred(batch, $"Enter  {_retryLabel}        Esc  back to the menu",
                new Vector2(centreX, 410), ForgeColours.Steel * 0.7f, 0.9f);
        batch.End();
    }
}
