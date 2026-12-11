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
                _assets.Sounds.Play("ui_move", 0.45f);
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
            _assets.Sounds.Play("ui_move", 0.45f);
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

    // batch is already running with the canvas transform; the panels underneath need it finished first,
    // so everything drawn so far (the HUD) stays under the menu
    public void Draw(SpriteBatch batch, Matrix transform)
    {
        batch.End();
        var comic = _assets.Comic;
        float w = CherryForgeGame.CanvasWidth, h = CherryForgeGame.CanvasHeight;
        comic.Begin(transform);
        comic.Quad(new(0, 0), new(w, 0), new(w, h), new(0, h), ForgeColours.Obsidian * 0.82f);
        comic.Halftone(0, 0, w, h, 16, 3.5f, 0.3f, ForgeColours.Molten * 0.06f);
        if (_showingMoves)
            comic.Panel(PanelLeft - 30, 40, PanelRight - PanelLeft + 60, h - 90, 10, new Color(20, 16, 20) * 0.95f, border: 3, shadow: 8);
        else
            DrawMenuPanels(comic);
        comic.Flush();
        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: transform);

        if (_showingMoves)
            DrawMoveList(batch);
        else
            DrawMenu(batch);
    }

    private float ItemY(int i) => 300 + i * 52;

    private void DrawMenuPanels(ComicUi comic)
    {
        float centre = CherryForgeGame.CanvasWidth / 2f;
        comic.SpeedLines(new Vector2(centre, 200), 120, 700, 40, 0.2f, ForgeColours.Molten * 0.16f);
        comic.Burst(new Vector2(centre, 200), 90, 130, 14, 0.1f, new Color(42, 30, 34), border: 4);
        for (int i = 0; i < Items.Length; i++)
        {
            bool selected = i == _selected;
            comic.Panel(centre - 170 + (selected ? 14 : 0), ItemY(i) - 8, 340, 40, 10,
                selected ? ForgeColours.Molten : new Color(42, 38, 46), border: selected ? 3 : 2, shadow: selected ? 7 : 4);
        }
        comic.Panel(centre - 260, 548, 520, 26, 6, new Color(20, 16, 20) * 0.95f, border: 2, shadow: 3);
    }

    private void DrawMenu(SpriteBatch batch)
    {
        float centre = CherryForgeGame.CanvasWidth / 2f;
        ComicText.Extruded(batch, _assets.BigFont, "PAUSED", new Vector2(centre, 200), ForgeColours.Steel, ForgeColours.Molten, 0.9f, depth: 6, ink: 3);

        for (int i = 0; i < Items.Length; i++)
        {
            bool selected = i == _selected;
            string label = i == 3 ? _quitLabel : Items[i];
            var at = new Vector2(centre + (selected ? 14 : 0) + 5, ItemY(i) + 12);
            if (selected)
                ComicText.Extruded(batch, _assets.SmallFont, label, at, Color.White, new Color(120, 30, 20), 1.1f, depth: 2, ink: 2);
            else
                ComicText.Inked(batch, _assets.SmallFont, label, at, ForgeColours.Steel * 0.85f, 1.05f, ink: 1.5f);
        }

        _assets.SmallFont.DrawCentred(batch, "Up/Down choose   Enter select   P or Esc carry on",
            new Vector2(centre, 561), ForgeColours.Steel * 0.6f, 0.75f);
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
