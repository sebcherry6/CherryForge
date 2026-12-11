using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// Choose the arena, with a live preview panning across it, then fight.
public sealed class ArenaSelectScreen : IScreen
{
    private static readonly Rectangle Preview = new(250, 160, 780, 439);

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
        _assets.Sounds.Play("ui_move", 0.45f);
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

        var small = _assets.SmallFont;
        var big = _assets.BigFont;
        var comic = _assets.Comic;
        var transform = _game.CanvasTransform();
        float w = CherryForgeGame.CanvasWidth, h = CherryForgeGame.CanvasHeight;
        float centreX = w / 2f;

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: transform);
        comic.Begin(transform);

        // a dark page with speed lines coming off the preview, then the preview in an inked, shadowed frame
        comic.Quad(new(0, 0), new(w, 0), new(w, h), new(0, h), ForgeColours.Obsidian);
        comic.SpeedLines(new Vector2(centreX, Preview.Center.Y), 380, 900, 48, _tick * 0.0015f, ForgeColours.Molten * 0.18f);
        comic.Halftone(0, h - 170, w, 170, 14, 4f, 0, ForgeColours.Molten * 0.08f);
        comic.Panel(Preview.X - 6, Preview.Y - 6, Preview.Width + 12, Preview.Height + 12, 0, ComicUi.Ink, border: 4, shadow: 12);

        // the title caption, slanted, and the fighters' names in a paper box under it
        comic.Panel(centreX - 300, 30, 600, 70, 14, new Color(42, 30, 34), border: 3, shadow: 7);
        comic.Panel(centreX - 230, 108, 460, 28, 8, new Color(240, 230, 210), border: 2, shadow: 5);

        // arrows either side, as starbursts that kick when you change arena
        float kick = Math.Max(0, 1 - _tick / 12f);
        comic.Burst(new Vector2(Preview.X - 52, Preview.Center.Y), 16, 26 + kick * 10, 8, _tick * 0.03f, ForgeColours.Molten, border: 3);
        comic.Burst(new Vector2(Preview.Right + 52, Preview.Center.Y), 16, 26 + kick * 10, 8, -_tick * 0.03f, ForgeColours.Molten, border: 3);

        // the arena's name on a molten slab across the bottom of the preview
        var name = stage.DisplayName.ToUpperInvariant();
        float nameWidth = small.Measure(name, 1.2f).X + 70;
        comic.Panel(centreX - nameWidth / 2, Preview.Bottom - 22, nameWidth, 44, 12, ForgeColours.Molten, border: 3, shadow: 8);
        comic.Panel(32, h - 44, w - 64, 26, 6, new Color(20, 16, 20) * 0.95f, border: 2, shadow: 3);
        comic.Flush();

        // ---- on top: the preview and the words ----
        batch.Draw(world.Target, Preview, Color.White);

        ComicText.Extruded(batch, big, "CHOOSE THE ARENA", new Vector2(centreX, 64), ForgeColours.Steel, ForgeColours.Molten, 0.55f, depth: 5, ink: 3);
        small.DrawCentred(batch, $"{_setup.P1.Profile.ForgeName}   VS   {_setup.P2.Profile.ForgeName}",
            new Vector2(centreX, 122), ComicUi.Ink, 0.8f);

        small.DrawCentred(batch, "<", new Vector2(Preview.X - 52, Preview.Center.Y), ComicUi.Ink, 1.4f);
        small.DrawCentred(batch, ">", new Vector2(Preview.Right + 52, Preview.Center.Y), ComicUi.Ink, 1.4f);

        ComicText.Extruded(batch, small, name, new Vector2(centreX, Preview.Bottom), Color.White, new Color(120, 30, 20), 1.2f, depth: 3, ink: 2);
        var detail = arena.Native != null
            ? $"by {(stage.Author.Length > 0 ? stage.Author : "unknown")}   -   {_arena + 1} / {_assets.Arenas.Count}"
            : $"MUGEN test stage   -   {_arena + 1} / {_assets.Arenas.Count}";
        small.DrawCentred(batch, detail, new Vector2(centreX, Preview.Bottom + 52), ForgeColours.Steel * 0.55f, 0.75f);

        small.DrawCentred(batch, "Left/Right arena   Enter fight   Esc back to fighters",
            new Vector2(centreX, h - 31), ForgeColours.Steel * 0.6f, 0.72f);
        batch.End();
    }
}
