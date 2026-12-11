using CherryForge.Core.Characters;
using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// Choose your fighter. The grid is the launch roster in order - fighters that aren't made yet are
// there but locked - with P1's pick on the left and P2's on the right.
//   2 players: each moves their own cursor and picks at the same time
//   vs CPU / watch: P1 picks their fighter, then the opponent
// Once both are picked it moves on to the arena select.
//   Survival Circuit: just P1 picks, and it goes straight into the ladder
public sealed class CharacterSelectScreen : IScreen
{
    private const int Columns = 5;
    private const int CardWidth = 100;
    private const int CardHeight = 130;
    private const int Gap = 10;
    private const int GridTop = 150;
    private static readonly int GridLeft = (CherryForgeGame.CanvasWidth - (Columns * CardWidth + (Columns - 1) * Gap)) / 2;

    private static readonly Color P2Colour = new(110, 165, 255);

    private readonly CherryForgeGame _game;
    private readonly Assets _assets;
    private readonly GameMode _mode;
    private readonly IReadOnlyList<RosterEntry> _roster;
    private readonly int[] _cursor = new int[2];
    private readonly RosterEntry?[] _chosen = new RosterEntry?[2];
    private readonly int[] _locked = new int[2]; // "COMING SOON" flash per side
    private long _tick;

    // per side: a slash and a splash of blood when a fighter's picked, a jolt when the cursor moves
    private readonly int[] _picked = new int[2];
    private readonly int[] _moved = new int[2];
    private int _readyTime;

    public CharacterSelectScreen(CherryForgeGame game, GameMode mode, MatchSetup? last)
    {
        _game = game;
        _assets = game.Assets;
        _mode = mode;
        _roster = mode == GameMode.Training ? _assets.LabRoster : _assets.Roster;

        // start on last time's fighters, or the first two you can actually pick
        int first = IndexOf(last?.P1) ?? FirstAvailable(0);
        _cursor[0] = first;
        _cursor[1] = IndexOf(last?.P2) ?? FirstAvailable(first + 1, fallback: first);
    }

    private int? IndexOf(Character? character)
    {
        if (character == null)
            return null;
        for (int i = 0; i < _roster.Count; i++)
        {
            if (_roster[i].Character == character)
                return i;
        }
        return null;
    }

    private int FirstAvailable(int from, int fallback = 0)
    {
        for (int i = 0; i < _roster.Count; i++)
        {
            int index = (from + i) % _roster.Count;
            if (!_roster[index].IsLocked)
                return index;
        }
        return fallback;
    }

    private bool TwoPlayers => _mode == GameMode.VsHuman;

    // ---- update ------------------------------------------------------------------------------

    public void Update(InputState input)
    {
        _tick++;
        for (int i = 0; i < 2; i++)
        {
            if (_locked[i] > 0)
                _locked[i]--;
            if (_picked[i] > 0)
                _picked[i]--;
            if (_moved[i] > 0)
                _moved[i]--;
        }

        if (_mode == GameMode.Survival && _chosen[0] != null)
        {
            // the ladder picks the opponents - a moment to see your pick, then off you go
            if (MenuInput.ForPlayer(input, 1).Back || input.Back)
            {
                _chosen[0] = null;
                _readyTime = 0;
                return;
            }
            if (++_readyTime > 40)
                _game.StartSurvival(_chosen[0]!.Character!);
            return;
        }

        if (_chosen[0] != null && _chosen[1] != null)
        {
            // a short pause to see both picks, then on to the arena
            // changed your mind: P1 undoes their own pick in 2 player mode, otherwise the opponent's
            bool p1Back = MenuInput.ForPlayer(input, 1).Back;
            bool p2Back = TwoPlayers && MenuInput.ForPlayer(input, 2).Back;
            if (p1Back || p2Back)
            {
                _chosen[TwoPlayers && p1Back ? 0 : 1] = null;
                _readyTime = 0;
                return;
            }
            if (++_readyTime > 40)
                _game.ShowArenaSelect(new MatchSetup(_mode, _chosen[0]!.Character!, _chosen[1]!.Character!));
            return;
        }

        if (TwoPlayers)
        {
            Handle(0, MenuInput.ForPlayer(input, 1));
            Handle(1, MenuInput.ForPlayer(input, 2));
            return;
        }

        // one person picks both sides, with any of the usual menu keys
        var p1 = MenuInput.ForPlayer(input, 1);
        var menu = new MenuInput(
            p1.Left || input.MenuLeft, p1.Right || input.MenuRight, p1.Up || input.MenuUp, p1.Down || input.MenuDown,
            p1.Confirm || input.Confirm, p1.Back || input.Back);
        Handle(_chosen[0] == null ? 0 : 1, menu);
    }

    private void Handle(int side, MenuInput menu)
    {
        if (_chosen[side] != null)
        {
            if (menu.Back)
            {
                _chosen[side] = null;
                _assets.Sounds.Play("block", 0.4f);
            }
            return;
        }

        if (menu.Back)
        {
            // back out: to your own pick in 1 player modes, otherwise to the main menu
            if (!TwoPlayers && side == 1)
                _chosen[0] = null;
            else if (_chosen[0] == null && _chosen[1] == null)
                _game.ShowMainMenu();
            return;
        }

        int count = _roster.Count;
        int cursor = _cursor[side];
        if (menu.Left) cursor = (cursor - 1 + count) % count;
        if (menu.Right) cursor = (cursor + 1) % count;
        if (menu.Up && cursor - Columns >= 0) cursor -= Columns;
        if (menu.Down && cursor + Columns < count) cursor += Columns;
        if (cursor != _cursor[side])
        {
            _cursor[side] = cursor;
            _moved[side] = 8;
            _assets.Sounds.Play("ui_move", 0.45f, side == 0 ? -0.1f : 0.1f);
        }

        if (menu.Confirm)
        {
            var entry = _roster[_cursor[side]];
            if (entry.IsLocked)
            {
                _locked[side] = 50;
                _assets.Sounds.Play("block", 0.5f);
            }
            else
            {
                _chosen[side] = entry;
                _picked[side] = 30;
                _assets.Sounds.Play("hit_heavy", 0.9f, -0.3f);
                _assets.Sounds.Play("ko", 0.35f, 0.2f);
            }
        }
    }

    // ---- draw --------------------------------------------------------------------------------

    public void Draw(SpriteBatch batch)
    {
        var device = _game.GraphicsDevice;
        device.SetRenderTarget(null);
        device.Clear(Color.Black);

        var small = _assets.SmallFont;
        var big = _assets.BigFont;

        // the page underneath, comic style: dark, speed lines bursting out from the title, furnace-glow
        // halftone coming up from below, and the title in a slanted caption
        float w = CherryForgeGame.CanvasWidth, h = CherryForgeGame.CanvasHeight;
        var comic = _assets.Comic;
        comic.Begin(_game.CanvasTransform());
        comic.Quad(new(0, 0), new(w, 0), new(w, h), new(0, h), ForgeColours.Obsidian);
        comic.SpeedLines(new Vector2(w / 2, 70), 200, 1100, 56, _tick * 0.001f, ForgeColours.Blood * 0.35f);
        comic.Halftone(0, h - 240, w, 240, 13, 4.5f, 0, ForgeColours.Blood * 0.35f);
        // behind each side's fighter: a dark splatter of a burst, and a slash when they're picked
        for (int side = 0; side < 2; side++)
        {
            if (!SideShown(side))
                continue;
            var centre = new Vector2(side == 0 ? 190 : w - 190, h - 250);
            float kick = _picked[side] / 30f;
            comic.Burst(centre, 120 + kick * 40, 190 + kick * 60, 13, _tick * 0.002f * (side == 0 ? 1 : -1),
                side == 0 ? new Color(70, 6, 10) : new Color(14, 26, 54), border: 4);
            if (_picked[side] > 0 || _chosen[side] != null)
            {
                float t = _picked[side] > 0 ? 1f - _picked[side] / 30f : 1f;
                for (int i = 0; i < 3; i++)
                {
                    var a = centre + new Vector2(-150 + i * 30, -170);
                    var b = Vector2.Lerp(a, centre + new Vector2(120 + i * 30, 170), Math.Min(1f, t * 2.5f));
                    comic.Quad(a, a + new Vector2(10, 0), b + new Vector2(10, 0), b, new Color(190, 16, 22) * 0.85f);
                }
            }
        }
        comic.Panel(w / 2 - 330, 28, 660, 64, 14, new Color(30, 10, 12), border: 3, shadow: 7);
        comic.Panel(w / 2 - 200, 96, 400, 24, 7, new Color(70, 8, 12), border: 2, shadow: 4);
        comic.Flush();

        Begin(batch, SamplerState.LinearClamp);
        ComicText.Extruded(batch, big, "CHOOSE YOUR FIGHTER", new Vector2(w / 2, 60), ForgeColours.Steel, new Color(110, 6, 12), 0.55f, depth: 5, ink: 3);
        small.DrawCentred(batch, ModeName(), new Vector2(w / 2, 108), ForgeColours.Steel, 0.72f);

        DrawGrid(batch);
        DrawSide(batch, 0);
        DrawSide(batch, 1);

        small.DrawCentred(batch, Hint(), new Vector2(CherryForgeGame.CanvasWidth / 2f, CherryForgeGame.CanvasHeight - 30),
            ForgeColours.Steel * 0.45f, 0.72f);
        batch.End();
    }

    private void Begin(SpriteBatch batch, SamplerState sampler) =>
        batch.Begin(samplerState: sampler, transformMatrix: _game.CanvasTransform());

    private string ModeName() => _mode switch
    {
        GameMode.VsHuman => "GRUDGE MATCH  -  2 PLAYERS",
        GameMode.Watch => "WATCH  -  CPU AGAINST CPU",
        GameMode.Training => "COMBAT LAB  -  TRAINING",
        GameMode.Survival => "SURVIVAL CIRCUIT",
        _ => "GRUDGE MATCH  -  VS CPU"
    };

    private string Hint() => TwoPlayers
        ? "P1: WASD + U pick, J back        P2: arrows + NumPad 4 pick, NumPad 1 back"
        : _mode == GameMode.Survival ? "Choose who climbs the Circuit   Enter pick   Esc back"
        : _chosen[0] == null ? "Choose your fighter   Enter pick   Esc back"
        : _mode == GameMode.Training ? "Now choose the training dummy   Enter pick   Esc back"
        : "Now choose the opponent   Enter pick   Esc back";

    private Rectangle CardRect(int index) => new(
        GridLeft + index % Columns * (CardWidth + Gap),
        GridTop + index / Columns * (CardHeight + Gap),
        CardWidth, CardHeight);

    private void DrawGrid(SpriteBatch batch)
    {
        var primitives = _assets.Primitives;
        var small = _assets.SmallFont;

        for (int i = 0; i < _roster.Count; i++)
        {
            var entry = _roster[i];
            var card = CardRect(i);
            bool hovered = (_cursor[0] == i) || (SideShown(1) && _cursor[1] == i);
            // the card you're on jolts when you land on it
            int jolt = hovered ? Math.Max(_moved[0] * (_cursor[0] == i ? 1 : 0), _moved[1] * (_cursor[1] == i ? 1 : 0)) : 0;
            card.Offset(0, -(hovered ? 4 : 0) - jolt / 2);
            primitives.Rect(batch, card.X, card.Y, card.Width, card.Height,
                entry.IsLocked ? new Color(12, 10, 12) : hovered ? new Color(48, 14, 16) : new Color(22, 18, 20));
            // a red glow coming up from the bottom of the one you're on
            if (hovered && !entry.IsLocked)
                primitives.Dot(batch, new Vector2(card.Center.X, card.Bottom), card.Width * 0.7f, new Color(200, 20, 20) * 0.25f, soft: true);

            if (entry.Character is { } character)
            {
                // the fighter standing in the card, feet near the bottom
                batch.End();
                Begin(batch, FighterPortrait.SamplerFor(character));
                // everyone you're not looking at stands back in the gloom
                _assets.Portraits.Draw(batch, character, 1, new Vector2(card.Center.X, card.Bottom - 24), 1.2f, _tick, false,
                    hovered ? Color.White : new Color(110, 100, 100));
                batch.End();
                Begin(batch, SamplerState.LinearClamp);
            }
            else
            {
                _assets.BigFont.DrawCentred(batch, "?", new Vector2(card.Center.X, card.Center.Y - 10), ForgeColours.Steel * 0.12f, 0.8f);
            }

            // name band along the bottom
            primitives.Rect(batch, card.X, card.Bottom - 22, card.Width, 22, ForgeColours.Obsidian * 0.85f);
            small.DrawCentred(batch, Shorten(entry.Name, 11), new Vector2(card.Center.X, card.Bottom - 12),
                entry.IsLocked ? ForgeColours.Steel * 0.3f : ForgeColours.Steel, 0.62f);
        }

        // cursors on top: P1 molten, P2 blue, P2 inset if they're on the same card
        for (int side = 1; side >= 0; side--)
        {
            if (!SideShown(side))
                continue;
            var card = CardRect(_cursor[side]);
            card.Offset(0, -4 - _moved[side] / 2);
            int inset = side == 1 && _cursor[0] == _cursor[1] ? 5 : 0;
            var colour = side == 0 ? ForgeColours.Molten : P2Colour;
            bool chosen = _chosen[side] != null;
            float pulse = chosen ? 1f : 0.65f + 0.35f * MathF.Sin(_tick * 0.15f);
            primitives.Outline(batch, card.X - 3 + inset, card.Y - 3 + inset, card.Width + 6 - inset * 2, card.Height + 6 - inset * 2,
                colour * pulse, chosen ? 4 : 3);
            small.Draw(batch, SideTag(side), new Vector2(card.X + inset + 2, card.Y + inset + 1), colour, 0.6f);
        }
    }

    // in 1 player modes the opponent's cursor only appears once you've picked
    // and in the Survival Circuit there isn't one
    private bool SideShown(int side) => side == 0 || (_mode != GameMode.Survival && (TwoPlayers || _chosen[0] != null));

    private string SideTag(int side) => side == 0 ? (_mode == GameMode.Watch ? "CPU 1" : "P1")
        : TwoPlayers ? "P2" : _mode == GameMode.Watch ? "CPU 2" : _mode == GameMode.Training ? "DUMMY" : "CPU";

    private void DrawSide(SpriteBatch batch, int side)
    {
        if (!SideShown(side))
            return;

        var small = _assets.SmallFont;
        var big = _assets.BigFont;
        var entry = _chosen[side] ?? _roster[_cursor[side]];
        bool left = side == 0;
        float edge = left ? 40 : CherryForgeGame.CanvasWidth - 40;
        float centreX = left ? 190 : CherryForgeGame.CanvasWidth - 190;
        var colour = left ? ForgeColours.Molten : P2Colour;

        void Text(BitmapFont font, string text, float y, Color c, float scale)
        {
            if (left)
                font.Draw(batch, text, new Vector2(edge, y), c, scale);
            else
                font.DrawRightAligned(batch, text, new Vector2(edge, y), c, scale);
        }

        Text(small, SideTag(side), 138, colour, 0.8f);
        Text(big, entry.Name, 156, ForgeColours.Steel, 0.6f);

        var character = entry.Character;
        var profile = character?.Profile;
        var subtitle = profile is { RealName.Length: > 0 } ? $"{profile.RealName}  -  {entry.Style}" : entry.Style;
        Text(small, subtitle, 204, ForgeColours.Steel * 0.6f, 0.7f);

        if (profile is { Bio.Length: > 0 })
        {
            float y = 232;
            foreach (var line in TextWrap.Lines(small, profile.Bio, 300, 0.62f).Take(4))
            {
                Text(small, line, y, ForgeColours.Steel * 0.5f, 0.62f);
                y += 18;
            }
        }

        if (character == null)
        {
            big.DrawCentred(batch, "?", new Vector2(centreX, 520), ForgeColours.Steel * 0.1f, 2.4f);
        }
        else
        {
            // the fighter, big, standing at the bottom of the screen and facing the middle
            batch.End();
            var portrait = _assets.Portraits.PortraitImage(character);
            Begin(batch, portrait != null ? SamplerState.LinearClamp : FighterPortrait.SamplerFor(character));
            var feet = new Vector2(centreX, CherryForgeGame.CanvasHeight - 58);
            if (portrait != null)
            {
                float scale = 400f / portrait.Height;
                batch.Draw(portrait, feet, null, Color.White, 0f, new Vector2(portrait.Width / 2f, portrait.Height), scale,
                    left ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0f);
            }
            else
            {
                int palette = side == 1 && _chosen[0]?.Character == character ? 2 : 1;
                _assets.Portraits.Draw(batch, character, palette, feet, 4.2f, _tick, faceLeft: !left, Color.White);
            }
            batch.End();
            Begin(batch, SamplerState.LinearClamp);
        }

        // the Circuit: your best with this fighter, and whether they've beaten Crucible
        if (_mode == GameMode.Survival && character != null)
        {
            var settings = _game.Settings;
            int best = settings.SurvivalBest.GetValueOrDefault(character.Id);
            bool cleared = settings.SurvivalCleared.Contains(character.Id);
            Text(small, best > 0 ? $"BEST  {best:N0}" : "NO RUNS YET", 320, ForgeColours.Ember, 0.8f);
            if (cleared)
                Text(small, "CIRCUIT CLEARED", 344, ForgeColours.Molten, 0.7f);
        }

        if (_chosen[side] != null)
        {
            float pop = 1f + _picked[side] * 0.02f;
            var at = new Vector2(centreX, CherryForgeGame.CanvasHeight - 104);
            ComicText.Extruded(batch, big, "READY", at, new Color(245, 236, 220), left ? new Color(110, 6, 12) : new Color(20, 40, 90), 0.5f * pop, depth: 5, ink: 3);
        }
        else if (_locked[side] > 0)
            Text(small, "COMING SOON", CherryForgeGame.CanvasHeight - 110, ForgeColours.Ember, 0.9f);
    }

    private static string Shorten(string text, int length) =>
        text.Length <= length ? text : text[..(length - 2)] + "..";
}
