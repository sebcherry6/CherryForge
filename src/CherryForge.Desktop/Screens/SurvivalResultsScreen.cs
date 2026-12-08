using CherryForge.Core.Characters;
using CherryForge.Core.Survival;
using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// The end of a climb, cleared or not: how far you got, the final score, and whether it's a new best.
public sealed class SurvivalResultsScreen : IScreen
{
    private readonly CherryForgeGame _game;
    private readonly SurvivalRun _run;
    private readonly Character _player;
    private readonly bool _cleared;
    private readonly bool _newBest;
    private int _time;

    public SurvivalResultsScreen(CherryForgeGame game, SurvivalRun run, Character player, bool cleared, bool newBest)
    {
        _game = game;
        _run = run;
        _player = player;
        _cleared = cleared;
        _newBest = newBest;
    }

    public void Update(InputState input)
    {
        _time++;
        if (_time < 40)
            return;

        var p1 = MenuInput.ForPlayer(input, 1);
        if (input.Confirm || input.Back || p1.Confirm || p1.Back)
            _game.ShowMainMenu();
    }

    public void Draw(SpriteBatch batch)
    {
        var device = _game.GraphicsDevice;
        var assets = _game.Assets;
        device.SetRenderTarget(null);
        device.Clear(Color.Black);

        var small = assets.SmallFont;
        var big = assets.BigFont;
        float centreX = CherryForgeGame.CanvasWidth / 2f;
        float fade = Math.Min(1f, _time / 40f);
        int best = _game.Settings.SurvivalBest.GetValueOrDefault(_player.Id);

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: _game.CanvasTransform());
        var title = _cleared ? "CIRCUIT CLEARED" : "CIRCUIT OVER";
        big.DrawCentred(batch, title, new Vector2(centreX + 4, 164), ForgeColours.Molten * fade, 0.8f);
        big.DrawCentred(batch, title, new Vector2(centreX, 160), ForgeColours.Steel * fade, 0.8f);
        small.DrawCentred(batch, _player.Profile.ForgeName, new Vector2(centreX, 230), ForgeColours.Ember * fade, 0.9f);

        small.DrawCentred(batch, $"stages cleared  {_run.StagesCleared} / {_run.Ladder.Count}", new Vector2(centreX, 300),
            ForgeColours.Steel * 0.7f * fade, 0.8f);
        if (_run.Continues > 0)
            small.DrawCentred(batch, $"continues  {_run.Continues}", new Vector2(centreX, 330), ForgeColours.Steel * 0.5f * fade, 0.7f);

        big.DrawCentred(batch, $"{_run.Score:N0}", new Vector2(centreX, 380), ForgeColours.Steel * fade, 0.9f);
        if (_newBest && _run.Score > 0)
        {
            float pulse = 0.6f + 0.4f * MathF.Sin(_time * 0.15f);
            small.DrawCentred(batch, "NEW BEST", new Vector2(centreX, 470), ForgeColours.Molten * pulse * fade, 1f);
        }
        else
        {
            small.DrawCentred(batch, $"best  {best:N0}", new Vector2(centreX, 470), ForgeColours.Steel * 0.5f * fade, 0.8f);
        }

        if (_time >= 40)
            small.DrawCentred(batch, "Enter  back to the menu", new Vector2(centreX, CherryForgeGame.CanvasHeight - 60),
                ForgeColours.Steel * 0.5f, 0.8f);
        batch.End();
    }
}
