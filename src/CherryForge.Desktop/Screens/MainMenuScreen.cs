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
    private enum ItemKind { Mode, Story, Endings, ComingSoon, LiveFire, Replays, Music, Sound, Gore, Difficulty, P1Inputs, P2Inputs, Quit }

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
        new("LIVE FIRE", "Online - duels and tournaments, crossplay", ItemKind.LiveFire),
        new("REPLAYS", "Watch your saved fights again", ItemKind.Replays),
        new("DIFFICULTY", "How hard the CPU fights - everywhere, the story included", ItemKind.Difficulty),
        new("P1 INPUTS", "Simple: Forge + a direction does your specials, no motions", ItemKind.P1Inputs),
        new("P2 INPUTS", "Simple: Forge + a direction does your specials, no motions", ItemKind.P2Inputs),
        new("GORE", "Meltdowns in full, or a flash and a fade", ItemKind.Gore),
        new("MUSIC", "Left/Right: how loud the music is", ItemKind.Music),
        new("SOUND", "Left/Right: how loud the fights are", ItemKind.Sound),
        new("QUIT", "", ItemKind.Quit)
    };

    private readonly CherryForgeGame _game;
    private readonly Assets _assets;
    private int _selected;
    private long _tick;
    private int _nope; // a little shake when a greyed-out mode is picked
    private int _slash; // a blade-swipe across the item you've just moved to
    private int _lightning;
    private readonly Random _random = new(613);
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
        if (_slash > 0)
            _slash--;
        if (_lightning > 0)
            _lightning--;
        else if (_random.Next(600) == 0)
            _lightning = 7;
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
        if (item.Kind is ItemKind.Music or ItemKind.Sound && sideways)
        {
            _game.ChangeVolume(item.Kind == ItemKind.Music, input.MenuRight ? 1 : -1);
            _assets.Sounds.Play(item.Kind == ItemKind.Sound ? "hit_light" : "ui_move", 0.6f);
        }
        if (item.Kind == ItemKind.Difficulty && sideways)
            _game.CycleDifficulty(input.MenuRight ? 1 : -1);
        if (item.Kind is ItemKind.P1Inputs or ItemKind.P2Inputs && sideways)
            _game.ToggleSimpleInputs(item.Kind == ItemKind.P1Inputs ? 1 : 2);
        if (sideways && item.Kind is ItemKind.Difficulty or ItemKind.P1Inputs or ItemKind.P2Inputs)
            _assets.Sounds.Play("ui_move", 0.45f);

        // Left/Right on The Protocol picks the chapter, out of the ones you've reached
        if (item.Kind == ItemKind.Story && (input.MenuLeft || input.MenuRight))
        {
            int unlocked = _game.StoryChaptersUnlocked;
            _chapter = (_chapter + (input.MenuRight ? 1 : -1) + unlocked) % unlocked;
            _assets.Sounds.Play("ui_move", 0.45f);
        }

        if (input.Confirm)
        {
            switch (item.Kind)
            {
                case ItemKind.Mode:
                    _assets.Sounds.Play("hit_heavy", 0.6f);
                    _game.ShowCharacterSelect(item.Mode);
                    return;
                case ItemKind.LiveFire:
                    _assets.Sounds.Play("hit_heavy", 0.6f);
                    _game.ShowScreen(new LiveFireScreen(_game));
                    return;
                case ItemKind.Replays:
                    _assets.Sounds.Play("hit_heavy", 0.6f);
                    _game.ShowScreen(new ReplaysScreen(_game));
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
        _slash = 12;
        _assets.Sounds.Play("swing", 0.3f, (float)(_random.NextDouble() * 0.3 - 0.15));
    }

    // the menu's background: the Heart Chamber in 3D if it's there, the Forge Floor if not
    private Arena BackgroundArena()
    {
        var chamber = _assets.Arenas.FirstOrDefault(a => a.Id == "heart-chamber" && a.Native?.Scene != null);
        return chamber ?? _assets.Arenas[_assets.FindArena("forge-floor")];
    }

    // the console leans back into the room, swung on its left edge
    private const float ConsoleYaw = -0.18f;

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
        // the same grade as the fights: crushed shadows, a bloody tint, grain
        _assets.Grade.Draw(batch, world.Target, area, world.SamplerFor(area), _tick);

        var transform = _game.CanvasTransform();
        var comic = _assets.Comic;
        var metal = _assets.Metal;
        var small = _assets.SmallFont;
        var big = _assets.BigFont;
        float w = CherryForgeGame.CanvasWidth;
        float h = CherryForgeGame.CanvasHeight;

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: transform);

        // the room falls away into the dark behind the console, and down the right edge; light shafts behind the logo
        comic.Begin(transform);
        var dark = Color.Black * 0.78f;
        comic.Quad(new(0, 0), new(760, 0), new(760, h), new(0, h), dark, Color.Transparent, Color.Transparent, dark);
        comic.Quad(new(w - 300, 0), new(w, 0), new(w, h), new(w - 300, h), Color.Transparent, Color.Black * 0.6f, Color.Black * 0.6f, Color.Transparent);
        comic.SpeedLines(new Vector2(92, 84), 50, 330, 36, _tick * 0.002f, ForgeColours.Blood * 0.5f);
        comic.Flush();

        // ---- the console: a gunmetal slab with a button for each item ----
        float shake = _nope > 0 ? MathF.Sin(_nope * 1.8f) * 6 : 0;
        var red = new Color(255, 40, 48);
        metal.Begin(transform);
        metal.World = CanvasCamera.Tilt(new Vector2(40, 400), ConsoleYaw, 0f);
        metal.Prism(MetalUi.Chamfered(40, 156, 500, 500, 18), 18, 5, MetalUi.GunmetalDark);
        for (int i = 0; i < Items.Length; i++)
        {
            var item = Items[i];
            var (x, y, width) = ItemBox(i, shake);
            bool selected = i == _selected;
            float slide = _slide[i];
            // the chosen button comes out of the console towards you
            float z = -18 - 10 * slide;
            var plate = Greyed(item) ? new Color(30, 32, 37) : Color.Lerp(new Color(44, 48, 55), new Color(70, 76, 86), slide);
            metal.Prism(new[] { new Vector2(x + 6, y), new Vector2(x + width, y), new Vector2(x + width - 6, y + 24), new Vector2(x, y + 24) },
                6, 2, plate, z);
            if (selected)
            {
                // a red light down its front edge and along its foot, and a lamp at the far end
                float throb = 0.8f + 0.2f * MathF.Sin(_tick * 0.15f);
                var strip = new[] { new Vector2(x + 10, y + 4), new Vector2(x + 13, y + 4), new Vector2(x + 9, y + 20), new Vector2(x + 6, y + 20) };
                metal.Fill(strip, z - 6.4f, red * throb);
                metal.Halo(strip, z - 6.5f, 10, red * (0.5f * throb));
                metal.Fill(new[] { new Vector2(x + 16, y + 22), new Vector2(x + width - 12, y + 22), new Vector2(x + width - 12.3f, y + 23),
                    new Vector2(x + 15.7f, y + 23) }, z - 6.4f, red * (0.8f * throb));
                var lamp = MetalUi.Hexagon(new Vector2(x + width - 22, y + 12), 5);
                metal.Fill(lamp, z - 6.4f, red);
                metal.Halo(lamp, z - 6.5f, 9, red * 0.5f);
                // the swipe: a bright cut racing across the button when you land on it
                if (_slash > 0)
                {
                    float t = 1f - _slash / 12f;
                    float tip = x + width * Math.Min(1f, t * 1.6f);
                    metal.Fill(new[] { new Vector2(x + 8, y + 6), new Vector2(tip, y + 6), new Vector2(tip - 4, y + 18), new Vector2(x + 4, y + 18) },
                        z - 6.45f, new Color(255, 220, 210) * (0.35f * (1 - t)));
                }
            }
            var label = Label(item);
            var words = Greyed(item) ? ForgeColours.Steel * 0.28f
                : selected ? new Color(240, 244, 248) : new Color(170, 178, 188);
            metal.Text(small, label, new Vector2(x + 22, y + 1), selected ? 0.9f : 0.85f, words, z - 6.3f);
        }

        // what the chosen item does, on a readout screen
        metal.World = Matrix.Identity;
        var chosen = Items[_selected];
        if (chosen.Detail.Length > 0)
        {
            metal.Prism(MetalUi.Chamfered(660, 588, 580, 52, 10), 10, 3, MetalUi.GunmetalDark);
            float glass = metal.Well(MetalUi.Chamfered(670, 596, 560, 36, 6), -10, 4, 2, MetalUi.Wall, new Color(6, 10, 16));
            metal.Text(small, chosen.Detail, new Vector2(684, 602), 0.8f, new Color(120, 200, 255), glass - 0.1f);
            metal.Text(small, chosen.Detail, new Vector2(684, 602), 0.8f, new Color(40, 120, 255) * 0.4f, glass - 0.2f, glow: true);
        }

        // footer
        metal.Prism(MetalUi.Chamfered(32, h - 44, w - 64, 28, 6), 8, 2.5f, MetalUi.GunmetalDark);
        metal.Text(small, "Up/Down choose   Enter select   Left/Right change a setting or chapter   Esc quit   F11 fullscreen",
            new Vector2(52, h - 42), 0.72f, new Color(140, 150, 162), -8.3f);
        metal.Flush();

        // lightning now and then, lighting the whole room up for a moment
        if (_lightning > 0)
        {
            comic.Begin(transform);
            comic.Quad(new(0, 0), new(w, 0), new(w, h), new(0, h), new Color(190, 180, 255) * (0.10f * _lightning / 7f));
            comic.Flush();
        }

        // ---- the title, in chrome ----
        BrandLogo.Draw(batch, _assets.Primitives, new Vector2(92, 84), 46);
        ComicText.ExtrudedLeft(batch, big, "CHERRYFORGE", new Vector2(160, 46), ForgeColours.Steel, new Color(200, 10, 20), 1.25f, depth: 6, ink: 3);
        small.Draw(batch, "WEBCHERRY  PRESENTS", new Vector2(166, 116), ForgeColours.Steel * 0.75f, 0.66f);

        batch.End();
    }

    // where item i's button sits on the console: x, y, width. The chosen one slides out to the right.
    private (float X, float Y, float Width) ItemBox(int i, float shake)
    {
        float slide = _slide.Length > i ? _slide[i] : 0;
        float x = 62 + slide * 18 + (i == _selected ? shake : 0);
        float y = 172 + i * 29;
        // the buttons step in a little down the console
        float width = 440 - i * 2 + slide * 10;
        return (x, y, width);
    }

    // 0-10 as a little meter
    private static string Bar(int level) => level == 0 ? "OFF" : new string('|', level) + new string('.', 10 - level);

    private bool Greyed(Item item) =>
        item.Kind == ItemKind.ComingSoon || (item.Kind == ItemKind.Story && _assets.Story == null)
        || (item.Kind == ItemKind.Endings && _assets.Survival == null);

    private string Label(Item item) => item.Kind switch
    {
        ItemKind.Gore => $"GORE   {(_game.Settings.Gore ? "ON" : "OFF")}",
        ItemKind.Music => $"MUSIC   <  {Bar(_game.Settings.MusicVolume)}  >",
        ItemKind.Sound => $"SOUND   <  {Bar(_game.Settings.SoundVolume)}  >",
        ItemKind.Difficulty => $"DIFFICULTY   <  {_game.Settings.Difficulty.ToString().ToUpperInvariant()}  >",
        ItemKind.P1Inputs => $"P1 INPUTS   {(_game.Settings.P1SimpleInputs ? "SIMPLE" : "CLASSIC")}",
        ItemKind.P2Inputs => $"P2 INPUTS   {(_game.Settings.P2SimpleInputs ? "SIMPLE" : "CLASSIC")}",
        ItemKind.Endings when _endingsCount.Length > 0 => $"ENDINGS   {_endingsCount}",
        ItemKind.Story when _assets.Story != null => $"THE PROTOCOL   <  {_assets.Story.Chapters[_chapter].Title}  >",
        _ => item.Label
    };
}
