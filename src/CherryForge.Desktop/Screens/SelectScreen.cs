using CherryForge.Branding;
using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// Pick an arena (with a live, slowly panning preview) and a mode, then fight.
public sealed class SelectScreen : IScreen
{
    private static readonly (GameMode Mode, string Label, string Detail)[] Modes =
    {
        (GameMode.VsCpu, "1P VS CPU", "You against the computer"),
        (GameMode.VsHuman, "1P VS 2P", "Two players, one keyboard or two pads"),
        (GameMode.Watch, "CPU VS CPU", "Sit back and watch")
    };

    private static readonly string[] ControlLines =
    {
        "P1   W A S D move   U I O punch (x y z)   J K L kick (a b c)   Space start",
        "P2   Arrows move   NumPad 4 5 6 punch   NumPad 1 2 3 kick   NumPad 0 start",
        "Gamepads   X Y punch   A B kick   Bumpers z c   Start",
        "Specials   down, down-forward, forward + punch (Kung Fu Palm) and more from the CMD file"
    };

    private readonly CherryForgeGame _game;
    private readonly Assets _assets;
    private int _arena;
    private int _mode;
    private long _tick;

    public SelectScreen(CherryForgeGame game, int arena, GameMode mode)
    {
        _game = game;
        _assets = game.Assets;
        _arena = Math.Clamp(arena, 0, _assets.Arenas.Count - 1);
        _mode = Array.FindIndex(Modes, m => m.Mode == mode);
    }

    public void Update(InputState input)
    {
        _tick++;
        int arenaCount = _assets.Arenas.Count;

        if (input.MenuLeft)
            _arena = (_arena - 1 + arenaCount) % arenaCount;
        if (input.MenuRight)
            _arena = (_arena + 1) % arenaCount;
        if (input.MenuUp)
            _mode = (_mode - 1 + Modes.Length) % Modes.Length;
        if (input.MenuDown)
            _mode = (_mode + 1) % Modes.Length;

        if (input.Confirm)
            _game.StartFight(_arena, Modes[_mode].Mode);
        else if (input.Back)
            _game.Exit();
    }

    public void Draw(SpriteBatch batch)
    {
        var device = _game.GraphicsDevice;
        var arena = _assets.Arenas[_arena];
        var stage = arena.Stage;

        // render the preview first, panning across the stage
        float cameraX = MathF.Sin(_tick / 200f) * stage.CameraBoundRight;
        device.SetRenderTarget(_assets.World.Target);
        device.Clear(Color.Black);
        _assets.StageRenderer.DrawLayer(batch, stage, arena.Sprites, 0, cameraX, 0, _tick);
        _assets.StageRenderer.DrawLayer(batch, stage, arena.Sprites, 1, cameraX, 0, _tick);
        device.SetRenderTarget(null);

        device.Clear(Color.Black);
        var primitives = _assets.Primitives;
        var small = _assets.SmallFont;
        var big = _assets.BigFont;

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: _game.CanvasTransform());

        primitives.Rect(batch, 0, 0, CherryForgeGame.CanvasWidth, CherryForgeGame.CanvasHeight, BrandColours.Background);
        primitives.Rect(batch, 0, 0, CherryForgeGame.CanvasWidth, 4, BrandColours.PrimaryAccent);

        // header
        BrandLogo.Draw(batch, primitives, new Vector2(86, 74), 46);
        big.Draw(batch, "CHERRYFORGE", new Vector2(146, 40), BrandColours.Text, 0.72f);
        small.Draw(batch, "2D fighting engine by WebCherry  -  MUGEN content compatible", new Vector2(150, 96), BrandColours.Text * 0.55f);

        // preview, drawn with sharp pixels
        var preview = new Rectangle(48, 150, 560, 420);
        batch.End();
        batch.Begin(samplerState: SamplerState.PointClamp, transformMatrix: _game.CanvasTransform());
        batch.Draw(_assets.World.Target, preview, Color.White);
        batch.End();
        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: _game.CanvasTransform());
        primitives.Outline(batch, preview.X - 2, preview.Y - 2, preview.Width + 4, preview.Height + 4, BrandColours.PrimaryAccent, 2);

        // arena details
        float x = 640;
        small.Draw(batch, "ARENA", new Vector2(x, 150), BrandColours.Text * 0.45f, 0.8f);
        small.Draw(batch, stage.DisplayName, new Vector2(x, 172), BrandColours.Text, 1.15f);
        small.Draw(batch, $"by {(stage.Author.Length > 0 ? stage.Author : "unknown")}", new Vector2(x, 202), BrandColours.Text * 0.55f, 0.85f);
        small.Draw(batch, $"<  {_arena + 1} / {_assets.Arenas.Count}  >", new Vector2(x, 232), BrandColours.SecondaryAccent, 0.9f);

        // modes
        small.Draw(batch, "MODE", new Vector2(x, 290), BrandColours.Text * 0.45f, 0.8f);
        for (int i = 0; i < Modes.Length; i++)
        {
            float y = 314 + i * 58;
            bool selected = i == _mode;
            if (selected)
            {
                primitives.Rect(batch, x - 12, y - 6, 290, 50, BrandColours.PrimaryAccent * 0.18f);
                primitives.Rect(batch, x - 12, y - 6, 3, 50, BrandColours.PrimaryAccent);
            }
            small.Draw(batch, Modes[i].Label, new Vector2(x, y), selected ? BrandColours.Text : BrandColours.Text * 0.5f);
            small.Draw(batch, Modes[i].Detail, new Vector2(x, y + 22), BrandColours.Text * (selected ? 0.6f : 0.3f), 0.75f);
        }

        // controls
        for (int i = 0; i < ControlLines.Length; i++)
            small.Draw(batch, ControlLines[i], new Vector2(48, 596 + i * 22), BrandColours.Text * 0.6f, 0.75f);

        small.DrawRightAligned(batch, "Left/Right arena   Up/Down mode   Enter fight   Esc quit   F11 fullscreen",
            new Vector2(CherryForgeGame.CanvasWidth - 24, CherryForgeGame.CanvasHeight - 30), BrandColours.SecondaryAccent, 0.75f);

        batch.End();
    }
}
