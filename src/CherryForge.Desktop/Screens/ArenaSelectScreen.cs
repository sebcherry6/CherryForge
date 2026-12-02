using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// Choose the arena, with a live preview panning across it, then fight.
public sealed class ArenaSelectScreen : IScreen
{
    private static readonly Rectangle Preview = new(240, 150, 800, 450);

    private readonly CherryForgeGame _game;
    private readonly Assets _assets;
    private readonly MatchSetup _setup;
    private int _arena;
    private long _tick;

    public ArenaSelectScreen(CherryForgeGame game, MatchSetup setup, int arena)
    {
        _game = game;
        _assets = game.Assets;
        _setup = setup;
        _arena = Math.Clamp(arena, 0, _assets.Arenas.Count - 1);
    }

    public void Update(InputState input)
    {
        _tick++;
        int count = _assets.Arenas.Count;

        if (input.MenuLeft)
            Change((_arena - 1 + count) % count);
        if (input.MenuRight)
            Change((_arena + 1) % count);

        var p1 = MenuInput.ForPlayer(input, 1);
        if (input.Confirm || p1.Confirm)
        {
            _assets.Sounds.Play("fight", 0.6f);
            _game.StartFight(_setup, _arena);
        }
        else if (input.Back || p1.Back)
        {
            _game.ShowCharacterSelect(_setup.Mode);
        }
    }

    private void Change(int arena)
    {
        _arena = arena;
        _tick = 0;
        _assets.Sounds.Play("swing", 0.25f);
    }

    public void Draw(SpriteBatch batch)
    {
        var device = _game.GraphicsDevice;
        var arena = _assets.Arenas[_arena];
        var stage = arena.Stage;
        var world = _assets.World;

        // the preview first, panning from side to side
        float cameraX = MathF.Sin(_tick / 200f) * stage.CameraBoundRight;
        device.SetRenderTarget(world.Target);
        device.Clear(Color.Black);
        _assets.DrawArena(batch, arena, 0, cameraX, 0, _tick, world.Transform);
        _assets.DrawArena(batch, arena, 1, cameraX, 0, _tick, world.Transform);
        device.SetRenderTarget(null);
        device.Clear(Color.Black);

        var primitives = _assets.Primitives;
        var small = _assets.SmallFont;
        var big = _assets.BigFont;
        float centreX = CherryForgeGame.CanvasWidth / 2f;

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: _game.CanvasTransform());
        primitives.Rect(batch, 0, 0, CherryForgeGame.CanvasWidth, CherryForgeGame.CanvasHeight, ForgeColours.Obsidian);
        primitives.Rect(batch, 0, 0, CherryForgeGame.CanvasWidth, 4, ForgeColours.Molten);

        big.DrawCentred(batch, "CHOOSE THE ARENA", new Vector2(centreX, 62), ForgeColours.Steel, 0.55f);
        small.DrawCentred(batch, $"{_setup.P1.Profile.ForgeName}   VS   {_setup.P2.Profile.ForgeName}",
            new Vector2(centreX, 108), ForgeColours.Ember * 0.9f, 0.85f);

        batch.Draw(world.Target, Preview, Color.White);
        primitives.Outline(batch, Preview.X - 2, Preview.Y - 2, Preview.Width + 4, Preview.Height + 4, ForgeColours.Molten, 2);

        // arrows either side of the preview
        small.DrawCentred(batch, "<", new Vector2(Preview.X - 50, Preview.Center.Y), ForgeColours.Steel * 0.6f, 2f);
        small.DrawCentred(batch, ">", new Vector2(Preview.Right + 50, Preview.Center.Y), ForgeColours.Steel * 0.6f, 2f);

        small.DrawCentred(batch, stage.DisplayName.ToUpperInvariant(), new Vector2(centreX, Preview.Bottom + 30), ForgeColours.Steel, 1.2f);
        var detail = arena.Native != null
            ? $"by {(stage.Author.Length > 0 ? stage.Author : "unknown")}   -   {_arena + 1} / {_assets.Arenas.Count}"
            : $"MUGEN test stage   -   {_arena + 1} / {_assets.Arenas.Count}";
        small.DrawCentred(batch, detail, new Vector2(centreX, Preview.Bottom + 62), ForgeColours.Steel * 0.5f, 0.75f);

        small.DrawCentred(batch, "Left/Right arena   Enter fight   Esc back to fighters",
            new Vector2(centreX, CherryForgeGame.CanvasHeight - 30), ForgeColours.Steel * 0.45f, 0.72f);
        batch.End();
    }
}
