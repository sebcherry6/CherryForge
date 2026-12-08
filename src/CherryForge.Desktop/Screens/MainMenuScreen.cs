using CherryForge.Branding;
using CherryForge.Core.Survival;
using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// The main menu, over The Forge Floor slowly panning behind it.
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

    public void Draw(SpriteBatch batch)
    {
        var device = _game.GraphicsDevice;
        var area = _game.CanvasArea();

        // The Forge Floor behind the menu, the camera drifting slowly across it
        var arena = _assets.Arenas[_assets.FindArena("forge-floor")];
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

        var primitives = _assets.Primitives;
        var small = _assets.SmallFont;
        var big = _assets.BigFont;
        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: _game.CanvasTransform());

        // darken the left side for the menu to sit on
        for (int i = 0; i < 16; i++)
            primitives.Rect(batch, i * 40, 0, 40, CherryForgeGame.CanvasHeight, ForgeColours.Obsidian * (0.92f - i * 0.055f));

        BrandLogo.Draw(batch, primitives, new Vector2(92, 84), 50);
        big.Draw(batch, "CHERRYFORGE", new Vector2(156, 48), ForgeColours.Steel, 0.8f);
        small.Draw(batch, "WebCherry presents", new Vector2(160, 112), ForgeColours.Steel * 0.5f, 0.8f);

        float x = 80;
        float shake = _nope > 0 ? MathF.Sin(_nope * 1.8f) * 6 : 0;
        for (int i = 0; i < Items.Length; i++)
        {
            var item = Items[i];
            float y = 172 + i * 38;
            bool selected = i == _selected;
            bool greyed = item.Kind == ItemKind.ComingSoon || (item.Kind == ItemKind.Story && _assets.Story == null)
                          || (item.Kind == ItemKind.Endings && _assets.Survival == null);
            float dx = selected ? 14 + shake : 0;

            if (selected)
            {
                primitives.Rect(batch, x - 20, y - 6, 520, 38, ForgeColours.Molten * 0.16f);
                primitives.Rect(batch, x - 20, y - 6, 4, 38, ForgeColours.Molten);
            }

            var label = item.Kind switch
            {
                ItemKind.Gore => $"GORE   {(_game.Settings.Gore ? "ON" : "OFF")}",
                ItemKind.Difficulty => $"DIFFICULTY   <  {_game.Settings.Difficulty.ToString().ToUpperInvariant()}  >",
                ItemKind.P1Inputs => $"P1 INPUTS   {(_game.Settings.P1SimpleInputs ? "SIMPLE" : "CLASSIC")}",
                ItemKind.P2Inputs => $"P2 INPUTS   {(_game.Settings.P2SimpleInputs ? "SIMPLE" : "CLASSIC")}",
                ItemKind.Endings when _endingsCount.Length > 0 => $"ENDINGS   {_endingsCount}",
                ItemKind.Story when _assets.Story != null => $"THE PROTOCOL   <  {_assets.Story.Chapters[_chapter].Title}  >",
                _ => item.Label
            };
            var colour = greyed ? ForgeColours.Steel * 0.3f : selected ? ForgeColours.Steel : ForgeColours.Steel * 0.7f;
            small.Draw(batch, label, new Vector2(x + dx, y), colour, 0.95f);
            if (selected && item.Detail.Length > 0)
                small.Draw(batch, item.Detail, new Vector2(x + dx, y + 21), ForgeColours.Ember * 0.85f, 0.62f);
        }

        small.Draw(batch, "Up/Down choose   Enter select   Left/Right change a setting or chapter   Esc quit   F11 fullscreen",
            new Vector2(40, CherryForgeGame.CanvasHeight - 34), ForgeColours.Steel * 0.45f, 0.72f);

        batch.End();
    }
}
