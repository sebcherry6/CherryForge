using CherryForge.Branding;
using CherryForge.Core.Survival;
using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// The main menu, comic-book style, over the 3D Heart Chamber slowly panning behind it.
// Modes that aren't built yet are listed (so you can see what's coming) but greyed out.
public sealed class MainMenuScreen : IScreen
{
    private enum ItemKind { Mode, Story, Endings, ComingSoon, Gore, Difficulty, P1Inputs, P2Inputs, Quit }

    private sealed record Item(string Label, string Detail, ItemKind Kind, GameMode Mode = GameMode.VsCpu);

    private static readonly Item[] Items =
    {
        new("GRUDGE MATCH", "You against the CPU", ItemKind.Mode, GameMode.VsCpu),
        new("GRUDGE MATCH  2 PLAYERS", "Two players on one PC", ItemKind.Mode, GameMode.VsHuman),
        new("WATCH", "CPU against CPU", ItemKind.Mode, GameMode.Watch),
        new("THE PROTOCOL", "Story mode", ItemKind.Story),
        new("SURVIVAL CIRCUIT", "Arcade ladder - eight fights, your rival, your shadow and Crucible", ItemKind.Mode, GameMode.Survival),
        new("ENDINGS", "Every Survival Circuit ending you've unlocked, and the credits", ItemKind.Endings),
        new("COMBAT LAB", "Training - frame data, hitboxes and a dummy", ItemKind.Mode, GameMode.Training),
        new("LIVE FIRE", "Online - coming soon", ItemKind.ComingSoon),
        new("DIFFICULTY", "How hard the CPU fights - everywhere, the story included", ItemKind.Difficulty),
        new("P1 INPUTS", "Simple: Forge + a direction does your specials, no motions", ItemKind.P1Inputs),
        new("P2 INPUTS", "Simple: Forge + a direction does your specials, no motions", ItemKind.P2Inputs),
        new("GORE", "Meltdowns in full, or a flash and a fade", ItemKind.Gore),
        new("QUIT", "", ItemKind.Quit)
    };

    private readonly CherryForgeGame _game;
    private readonly Assets _assets;
    private int _selected;
    private long _tick;
    private int _nope; // a little shake when a greyed-out mode is picked
    private int _chapter;
    private readonly string _endingsCount; // "3 / 10", or "" without a Survival Circuit
    private readonly float[] _slide = new float[Items.Length]; // how far each item has slid out (0-1)

    public MainMenuScreen(CherryForgeGame game, GameMode lastMode)
    {
        _game = game;
        _assets = game.Assets;
        _selected = Math.Max(0, Array.FindIndex(Items, i => i.Kind == ItemKind.Mode && i.Mode == lastMode));
        _chapter = Math.Clamp(game.Settings.StoryChapter, 0, game.StoryChaptersUnlocked - 1);

        var survival = game.Assets.Survival;
        if (survival != null)
        {
            var roster = game.Assets.Roster.Where(e => e.Character != null).Select(e => e.Character!.Id);
            var endings = EndingGallery.Build(survival, roster, game.Settings.SurvivalCleared);
            _endingsCount = $"{endings.Count(e => e.Unlocked)} / {endings.Count}";
        }
        else
        {
            _endingsCount = "";
        }
    }

    public void Update(InputState input)
    {
        _tick++;
        if (_nope > 0)
            _nope--;
        for (int i = 0; i < _slide.Length; i++)
            _slide[i] += ((i == _selected ? 1f : 0f) - _slide[i]) * 0.25f;

        if (input.MenuUp)
            Move(-1);
        if (input.MenuDown)
            Move(1);

        var item = Items[_selected];
        bool sideways = input.MenuLeft || input.MenuRight;
        if (item.Kind == ItemKind.Gore && sideways)
            _game.ToggleGore();
        if (item.Kind == ItemKind.Difficulty && sideways)
            _game.CycleDifficulty(input.MenuRight ? 1 : -1);
        if (item.Kind is ItemKind.P1Inputs or ItemKind.P2Inputs && sideways)
            _game.ToggleSimpleInputs(item.Kind == ItemKind.P1Inputs ? 1 : 2);
        if (sideways && item.Kind is ItemKind.Difficulty or ItemKind.P1Inputs or ItemKind.P2Inputs)
            _assets.Sounds.Play("swing", 0.25f);

        // Left/Right on The Protocol picks the chapter, out of the ones you've reached
        if (item.Kind == ItemKind.Story && (input.MenuLeft || input.MenuRight))
        {
            int unlocked = _game.StoryChaptersUnlocked;
            _chapter = (_chapter + (input.MenuRight ? 1 : -1) + unlocked) % unlocked;
            _assets.Sounds.Play("swing", 0.25f);
        }

        if (input.Confirm)
        {
            switch (item.Kind)
            {
                case ItemKind.Mode:
                    _assets.Sounds.Play("hit_heavy", 0.6f);
                    _game.ShowCharacterSelect(item.Mode);
                    return;
                case ItemKind.Endings when _assets.Survival != null:
                    _assets.Sounds.Play("hit_heavy", 0.6f);
                    _game.ShowScreen(new EndingsScreen(_game));
                    return;
                case ItemKind.Story when _assets.Story != null:
                    _assets.Sounds.Play("hit_heavy", 0.6f);
                    _game.StartStory(_chapter);
                    return;
                case ItemKind.Gore:
                    _game.ToggleGore();
                    break;
                case ItemKind.Difficulty:
                    _game.CycleDifficulty(1);
                    break;
                case ItemKind.P1Inputs or ItemKind.P2Inputs:
                    _game.ToggleSimpleInputs(item.Kind == ItemKind.P1Inputs ? 1 : 2);
                    break;
                case ItemKind.Quit:
                    _game.Exit();
                    return;
                default:
                    _nope = 12;
                    _assets.Sounds.Play("block", 0.5f);
                    break;
            }
        }

        if (input.Back)
            _game.Exit();
    }

    private void Move(int step)
    {
        _selected = (_selected + step + Items.Length) % Items.Length;
        _assets.Sounds.Play("swing", 0.25f);
    }

    // the menu's background: the Heart Chamber in 3D if it's there, the Forge Floor if not
    private Arena BackgroundArena()
    {
        var chamber = _assets.Arenas.FirstOrDefault(a => a.Id == "heart-chamber" && a.Native?.Scene != null);
        return chamber ?? _assets.Arenas[_assets.FindArena("forge-floor")];
    }

    public void Draw(SpriteBatch batch)
    {
        var device = _game.GraphicsDevice;
        var area = _game.CanvasArea();

        // the arena behind the menu, the camera drifting slowly across it
        var arena = BackgroundArena();
        var world = _assets.World;
        world.Fit(area);
        float cameraX = MathF.Sin(_tick / 400f) * arena.Stage.CameraBoundRight * 0.6f;
        device.SetRenderTarget(world.Target);
        device.Clear(Color.Black);
        _assets.DrawArena(batch, arena, 0, cameraX, 0, _tick, world.Transform);
        _assets.DrawArena(batch, arena, 1, cameraX, 0, _tick, world.Transform);
        device.SetRenderTarget(null);
        device.Clear(Color.Black);

        batch.Begin(samplerState: world.SamplerFor(area));
        batch.Draw(world.Target, area, Color.White);
        batch.End();

        var transform = _game.CanvasTransform();
        var comic = _assets.Comic;
        var small = _assets.SmallFont;
        var big = _assets.BigFont;
        float h = CherryForgeGame.CanvasHeight;

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: transform);
        comic.Begin(transform);

        // a dark slab down the left for the menu, cut on a slant like a comic panel, dotted towards its edge
        var slab = new Color(14, 10, 14) * 0.9f;
        comic.Quad(new(0, 0), new(640, 0), new(560, h), new(0, h), ComicUi.Ink);
        comic.Quad(new(0, 0), new(628, 0), new(548, h), new(0, h), slab);
        comic.Halftone(0, 0, 540, h, 14, 4.2f, 0, ForgeColours.Molten * 0.10f);

        // the title: speed lines and a starburst behind the logo, then a slanted caption under it
        float spin = _tick * 0.002f;
        comic.SpeedLines(new Vector2(92, 84), 60, 330, 36, spin, ForgeColours.Molten * 0.25f);
        comic.Burst(new Vector2(92, 84), 46, 64, 12, -spin * 3, ForgeColours.Molten);
        comic.Panel(150, 116, 238, 26, 8, new Color(240, 230, 210), border: 2, shadow: 4);

        // the items: slanted panels; the chosen one slides out, burns molten and gets a burst at its end
        float shake = _nope > 0 ? MathF.Sin(_nope * 1.8f) * 6 : 0;
        for (int i = 0; i < Items.Length; i++)
        {
            var (x, y, width) = ItemBox(i, shake);
            bool selected = i == _selected;
            var fill = selected ? ForgeColours.Molten : Greyed(Items[i]) ? new Color(28, 24, 28) : new Color(42, 38, 46);
            comic.Panel(x, y, width, 28, 9, fill, border: selected ? 3 : 2, shadow: selected ? 7 : 4);
            if (selected)
                comic.Burst(new Vector2(x + width + 20, y + 14), 10, 18, 8, _tick * 0.05f, ForgeColours.Heat, border: 3);
        }

        // what the chosen item does, in a paper caption box beside it
        var chosen = Items[_selected];
        if (chosen.Detail.Length > 0)
        {
            var (x, y, width) = ItemBox(_selected, shake);
            var size = small.Measure(chosen.Detail, 0.66f);
            comic.Panel(x + width + 48, y + 1, size.X + 24, 26, 6, new Color(240, 230, 210), border: 2, shadow: 5);
        }

        // footer
        comic.Panel(32, h - 44, 830, 26, 6, new Color(20, 16, 20) * 0.95f, border: 2, shadow: 3);
        comic.Flush();

        // ---- the words, on top of all that ----
        BrandLogo.Draw(batch, _assets.Primitives, new Vector2(92, 84), 46);
        ComicText.ExtrudedLeft(batch, big, "CHERRYFORGE", new Vector2(168, 36), ForgeColours.Steel, ForgeColours.Molten, 0.82f, depth: 6, ink: 3);
        small.DrawCentred(batch, "WEBCHERRY PRESENTS", new Vector2(273, 129), ComicUi.Ink, 0.62f);

        for (int i = 0; i < Items.Length; i++)
        {
            var item = Items[i];
            var (x, y, _) = ItemBox(i, shake);
            bool selected = i == _selected;
            var label = Label(item);
            var at = new Vector2(x + 18, y + 3);
            if (Greyed(item))
                small.Draw(batch, label, at, ForgeColours.Steel * 0.28f, 0.9f);
            else if (selected)
                ComicText.ExtrudedLeft(batch, small, label, at, Color.White, new Color(120, 30, 20), 0.92f, depth: 2, ink: 2);
            else
                ComicText.InkedLeft(batch, small, label, at, ForgeColours.Steel * 0.85f, 0.88f, ink: 1.5f);
        }

        if (chosen.Detail.Length > 0)
        {
            var (x, y, width) = ItemBox(_selected, shake);
            small.Draw(batch, chosen.Detail, new Vector2(x + width + 62, y + 6), ComicUi.Ink, 0.66f);
        }

        small.Draw(batch, "Up/Down choose   Enter select   Left/Right change a setting or chapter   Esc quit   F11 fullscreen",
            new Vector2(52, h - 40), ForgeColours.Steel * 0.6f, 0.7f);

        batch.End();
    }

    // where item i's panel sits: x, y, width. The chosen one slides out to the right.
    private (float X, float Y, float Width) ItemBox(int i, float shake)
    {
        float slide = _slide.Length > i ? _slide[i] : 0;
        float x = 54 + slide * 26 + (i == _selected ? shake : 0);
        float y = 176 + i * 37;
        // the slab's edge leans, so the panels get a little narrower down the screen
        float width = 420 - i * 3 + slide * 20;
        return (x, y, width);
    }

    private bool Greyed(Item item) =>
        item.Kind == ItemKind.ComingSoon || (item.Kind == ItemKind.Story && _assets.Story == null)
        || (item.Kind == ItemKind.Endings && _assets.Survival == null);

    private string Label(Item item) => item.Kind switch
    {
        ItemKind.Gore => $"GORE   {(_game.Settings.Gore ? "ON" : "OFF")}",
        ItemKind.Difficulty => $"DIFFICULTY   <  {_game.Settings.Difficulty.ToString().ToUpperInvariant()}  >",
        ItemKind.P1Inputs => $"P1 INPUTS   {(_game.Settings.P1SimpleInputs ? "SIMPLE" : "CLASSIC")}",
        ItemKind.P2Inputs => $"P2 INPUTS   {(_game.Settings.P2SimpleInputs ? "SIMPLE" : "CLASSIC")}",
        ItemKind.Endings when _endingsCount.Length > 0 => $"ENDINGS   {_endingsCount}",
        ItemKind.Story when _assets.Story != null => $"THE PROTOCOL   <  {_assets.Story.Chapters[_chapter].Title}  >",
        _ => item.Label
    };
}
