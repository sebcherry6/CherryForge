using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using CherryForge.Net;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace CherryForge.Desktop.Screens;

// Saved fights, newest first. Enter watches one, Delete gets rid of it, Esc goes back. Every finished fight
// outside the story and the Combat Lab is saved here (the newest fifty are kept).
public sealed class ReplaysScreen : IScreen
{
    private const int Rows = 9;

    public static string Folder =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "CherryForge", "replays");

    private readonly CherryForgeGame _game;
    private readonly Assets _assets;
    private List<(string Path, Replay Replay)> _replays;
    private int _selected;
    private int _top;
    private long _tick;
    private string _message = "";
    private int _messageTime;

    public ReplaysScreen(CherryForgeGame game)
    {
        _game = game;
        _assets = game.Assets;
        _replays = Replay.List(Folder).ToList();
    }

    public void Update(InputState input)
    {
        _tick++;
        if (_messageTime > 0)
            _messageTime--;
        if (input.Back)
        {
            _game.ShowMainMenu();
            return;
        }
        if (_replays.Count == 0)
            return;

        if (input.MenuUp || input.MenuDown)
        {
            _selected = (_selected + (input.MenuDown ? 1 : -1) + _replays.Count) % _replays.Count;
            _assets.Sounds.Play("ui_move", 0.45f);
        }
        _top = Math.Clamp(_top, Math.Max(0, _selected - Rows + 1), _selected);

        if (input.Pressed(Keys.Delete))
        {
            try
            {
                File.Delete(_replays[_selected].Path);
                _replays.RemoveAt(_selected);
                _selected = Math.Clamp(_selected, 0, Math.Max(0, _replays.Count - 1));
                _assets.Sounds.Play("block", 0.5f);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                Say("Couldn't delete that one");
            }
            return;
        }

        if (input.Confirm)
            Play(_replays[_selected].Replay);
    }

    private void Play(Replay replay)
    {
        if (replay.Version != Replay.CurrentVersion)
        {
            Say("That replay's from an older version of the game - it wouldn't play out the same");
            return;
        }
        var p1 = _assets.FindCharacter(replay.P1);
        var p2 = _assets.FindCharacter(replay.P2);
        if (p1 == null || p2 == null)
        {
            Say("A fighter in that replay isn't in this version of the game");
            return;
        }
        int arena = _assets.FindArena(replay.Arena);
        var setup = new MatchSetup(GameMode.Watch, p1, p2) { P2Colours = replay.P2Palette };
        _assets.Sounds.Play("fight", 0.8f);
        _game.ShowScreen(new FightScreen(_game, setup, _assets.Arenas[arena], arena, replay: new ReplayPlayback(replay, this)));
    }

    private void Say(string message)
    {
        _message = message;
        _messageTime = 240;
    }

    private string Describe(Replay replay)
    {
        string Name(string id, string? player) =>
            player ?? _assets.FindCharacter(id)?.DisplayName.ToUpperInvariant() ?? id.ToUpperInvariant();
        string fighters = $"{Name(replay.P1, replay.P1Name)}  VS  {Name(replay.P2, replay.P2Name)}";
        string winner = replay.Winner switch { 1 => "  -  P1 WINS", 2 => "  -  P2 WINS", _ => "" };
        int seconds = replay.FrameCount / 60;
        return $"{replay.When.LocalDateTime:dd MMM HH:mm}   {replay.Mode}   {fighters}{winner}   {seconds / 60}:{seconds % 60:00}";
    }

    public void Draw(SpriteBatch batch)
    {
        var device = _game.GraphicsDevice;
        device.SetRenderTarget(null);
        device.Clear(Color.Black);

        var comic = _assets.Comic;
        var small = _assets.SmallFont;
        var big = _assets.BigFont;
        var canvas = _game.CanvasTransform();
        float w = CherryForgeGame.CanvasWidth, h = CherryForgeGame.CanvasHeight;

        comic.Begin(canvas);
        comic.Quad(new(0, 0), new(w, 0), new(w, h), new(0, h), ForgeColours.Obsidian);
        comic.SpeedLines(new Vector2(w / 2, 80), 200, 1100, 56, _tick * 0.001f, ForgeColours.Blood * 0.3f);
        comic.Panel(w / 2 - 230, 30, 460, 66, 14, new Color(30, 10, 12), border: 3, shadow: 7);
        for (int row = 0; row < Rows && _top + row < _replays.Count; row++)
        {
            bool on = _top + row == _selected;
            comic.Panel(80 + (on ? 12 : 0), 140 + row * 52, w - 160, 40, 10,
                on ? ForgeColours.Blood : new Color(30, 24, 28), border: on ? 3 : 2, shadow: on ? 6 : 4);
        }
        comic.Panel(32, h - 44, w - 64, 26, 6, new Color(14, 8, 10) * 0.95f, border: 2, shadow: 3);
        comic.Flush();

        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: canvas);
        ComicText.Extruded(batch, big, "REPLAYS", new Vector2(w / 2, 62), ForgeColours.Steel, new Color(110, 6, 12), 0.62f, depth: 5, ink: 3);
        if (_replays.Count == 0)
            ComicText.Inked(batch, small, "NO REPLAYS YET - FINISHED FIGHTS ARE SAVED HERE", new Vector2(w / 2, 320), ForgeColours.Steel, 1.1f);
        for (int row = 0; row < Rows && _top + row < _replays.Count; row++)
        {
            bool on = _top + row == _selected;
            var label = Describe(_replays[_top + row].Replay);
            var at = new Vector2(w / 2 + (on ? 12 : 0), 160 + row * 52);
            if (on)
                ComicText.Inked(batch, small, label, at, new Color(245, 236, 220), 0.95f, 2);
            else
                ComicText.Inked(batch, small, label, at, ForgeColours.Steel * 0.85f, 0.9f, 1.5f);
        }
        if (_messageTime > 0)
            ComicText.Inked(batch, small, _message, new Vector2(w / 2, h - 80), new Color(255, 120, 110) * Math.Min(1f, _messageTime / 30f), 0.95f);
        small.DrawCentred(batch, "Up/Down choose   Enter watch   Delete remove   Esc back", new Vector2(w / 2, h - 31), ForgeColours.Steel * 0.6f, 0.75f);
        batch.End();
    }
}

// A replay being watched, and the screen to go back to afterwards
public sealed record ReplayPlayback(Replay Replay, IScreen Back);
