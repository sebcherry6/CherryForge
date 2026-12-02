using CherryForge.Core.Characters;
using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;

namespace CherryForge.Desktop.Screens;

public enum PauseChoice
{
    None,
    Resume,
    Restart,
    Quit
}

// The menu over a paused fight: resume, each fighter's move list, restart, quit.
// The move list is built from the fighter's own data (Core MoveList), so it's never out of date.
public sealed class PauseMenu
{
    private static readonly string[] Items = { "RESUME", "MOVE LIST", "RESTART", "QUIT" };

    private const float PanelLeft = 140, PanelRight = 1140, ListTop = 150, ListBottom = 610;

    private readonly Assets _assets;
    private readonly Character[] _fighters;
    private readonly string _quitLabel;
    private int _selected;

    // the move list: whose it is (0 = P1, 1 = P2) and how far it's scrolled
    private bool _showingMoves;
    private int _page;
    private float _scroll;

    public PauseMenu(Assets assets, Character p1, Character p2, string quitLabel)
    {
        _assets = assets;
        _fighters = p1 == p2 ? new[] { p1 } : new[] { p1, p2 };
        _quitLabel = quitLabel;
    }

    public PauseChoice Update(InputState input)
    {
        if (_showingMoves)
        {
            if (input.Back || input.Confirm || input.Pressed(Keys.P))
                _showingMoves = false;
            else if (_fighters.Length > 1 && (input.MenuLeft || input.MenuRight))
            {
                _page = 1 - _page;
                _scroll = 0;
                _assets.Sounds.Play("swing", 0.25f);
            }
            else if (input.Keyboard.IsKeyDown(Keys.Down) || input.Keyboard.IsKeyDown(Keys.S))
                _scroll += 6;
            else if (input.Keyboard.IsKeyDown(Keys.Up) || input.Keyboard.IsKeyDown(Keys.W))
                _scroll -= 6;
            return PauseChoice.None;
        }

        if (input.Back || input.Pressed(Keys.P))
            return PauseChoice.Resume;

        if (input.MenuUp || input.MenuDown)
        {
            _selected = (_selected + (input.MenuDown ? 1 : Items.Length - 1)) % Items.Length;
            _assets.Sounds.Play("swing", 0.25f);
        }

        if (!input.Confirm)
            return PauseChoice.None;

        _assets.Sounds.Play("hit_heavy", 0.5f);
        switch (_selected)
        {
            case 1:
                _showingMoves = true;
                _scroll = 0;
                return PauseChoice.None;
            case 2:
                return PauseChoice.Restart;
            case 3:
                return PauseChoice.Quit;
            default:
                return PauseChoice.Resume;
        }
    }

    public void Draw(SpriteBatch batch)
    {
        var primitives = _assets.Primitives;
        primitives.Rect(batch, 0, 0, CherryForgeGame.CanvasWidth, CherryForgeGame.CanvasHeight, ForgeColours.Obsidian * 0.82f);

        if (_showingMoves)
            DrawMoveList(batch);
        else
            DrawMenu(batch);
    }

    private void DrawMenu(SpriteBatch batch)
    {
        float centre = CherryForgeGame.CanvasWidth / 2f;
        _assets.BigFont.DrawCentred(batch, "PAUSED", new Vector2(centre, 200), ForgeColours.Steel, 0.9f);

        for (int i = 0; i < Items.Length; i++)
        {
            bool selected = i == _selected;
            float y = 300 + i * 50;
            string label = i == 3 ? _quitLabel : Items[i];
            if (selected)
                _assets.Primitives.Rect(batch, centre - 170, y - 6, 340, 40, ForgeColours.Molten * 0.25f);
            _assets.SmallFont.DrawCentred(batch, label, new Vector2(centre, y), selected ? ForgeColours.Ember : ForgeColours.Steel, 1.1f);
        }

        _assets.SmallFont.DrawCentred(batch, "Up/Down choose   Enter select   P or Esc carry on",
            new Vector2(centre, 560), ForgeColours.Steel * 0.5f, 0.75f);
    }

    private void DrawMoveList(SpriteBatch batch)
    {
        var small = _assets.SmallFont;
        var fighter = _fighters[_page];
        float centre = CherryForgeGame.CanvasWidth / 2f;

        _assets.BigFont.DrawCentred(batch, fighter.Profile.ForgeName, new Vector2(centre, 62), ForgeColours.Steel, 0.6f);
        string who = _fighters.Length > 1 ? (_page == 0 ? "P1" : "P2") + "   < Left / Right >" : "";
        small.DrawCentred(batch, $"MOVE LIST   {who}", new Vector2(centre, 112), ForgeColours.Ember, 0.8f);

        // the list scrolls; anything outside the panel isn't drawn
        float contentHeight = MeasureList(fighter);
        _scroll = Math.Clamp(_scroll, 0, Math.Max(0, contentHeight - (ListBottom - ListTop)));
        float y = ListTop - _scroll;

        foreach (var section in MoveList.For(fighter))
        {
            if (Visible(y))
                small.Draw(batch, section.Title, new Vector2(PanelLeft, y), ForgeColours.Molten, 0.8f);
            y += 30;
            foreach (var entry in section.Entries)
            {
                if (Visible(y))
                {
                    small.Draw(batch, entry.Name, new Vector2(PanelLeft + 20, y), ForgeColours.Steel, 0.85f);
                    small.Draw(batch, entry.Input, new Vector2(PanelLeft + 330, y), ForgeColours.Steel, 0.85f);
                    if (entry.Cost.Length > 0)
                        small.DrawRightAligned(batch, entry.Cost, new Vector2(PanelRight, y), ForgeColours.Ember, 0.8f);
                }
                y += 26;
                if (entry.Note.Length > 0)
                {
                    if (Visible(y))
                        small.Draw(batch, entry.Note, new Vector2(PanelLeft + 330, y - 2), ForgeColours.Steel * 0.5f, 0.68f);
                    y += 22;
                }
            }
            y += 12;
        }

        if (contentHeight > ListBottom - ListTop)
            small.DrawRightAligned(batch, "Up / Down to scroll", new Vector2(PanelRight, 112), ForgeColours.Steel * 0.4f, 0.7f);

        // which keys the button names mean
        string keys = _page == 0
            ? "LP U   MP I   HP O   LK J   MK K   HK L   FORGE H"
            : "LP Num4   MP Num5   HP Num6   LK Num1   MK Num2   HK Num3   FORGE Num8";
        small.DrawCentred(batch, keys, new Vector2(centre, 630), ForgeColours.Steel * 0.75f, 0.75f);
        small.DrawCentred(batch, "Pad: LP X   MP Y   HP RB   LK A   MK B   HK LB   FORGE trigger   -   inputs are for facing right",
            new Vector2(centre, 656), ForgeColours.Steel * 0.45f, 0.68f);
        small.DrawCentred(batch, "Esc back", new Vector2(centre, 686), ForgeColours.Steel * 0.35f, 0.68f);
    }

    private static bool Visible(float y) => y >= ListTop - 4 && y <= ListBottom;

    private static float MeasureList(Character fighter) =>
        MoveList.For(fighter).Sum(section => 30 + 12 + section.Entries.Sum(e => 26 + (e.Note.Length > 0 ? 22 : 0)));
}
