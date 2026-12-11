using CherryForge.Core.Characters;
using CherryForge.Core.Survival;
using CherryForge.Desktop.Graphics;
using CherryForge.Desktop.Input;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Screens;

// The Endings gallery: a card for every fighter's Survival Circuit ending. Clear the Circuit with someone
// and their card shows the last picture of their ending and plays it again on Enter. Until then it's just
// their shape in the dark. The credits are on the row underneath.
public sealed class EndingsScreen : IScreen
{
    private const int Columns = 5;
    private const float CardWidth = 220, CardHeight = 124, Gap = 24, RowHeight = 196;
    private const float GridTop = 170;

    private readonly CherryForgeGame _game;
    private readonly Assets _assets;
    private readonly IReadOnlyList<EndingEntry> _endings;
    private int _selected; // _endings.Count = the credits
    private long _tick;
    private int _nope;

    public EndingsScreen(CherryForgeGame game, int selected = 0)
    {
        _game = game;
        _assets = game.Assets;
        var roster = _assets.Roster.Where(e => e.Character != null).Select(e => e.Character!.Id);
        _endings = _assets.Survival != null
            ? EndingGallery.Build(_assets.Survival, roster, game.Settings.SurvivalCleared)
            : Array.Empty<EndingEntry>();
        _selected = Math.Clamp(selected, 0, _endings.Count);
    }

    private bool OnCredits => _selected == _endings.Count;
    private int Rows => (_endings.Count + Columns - 1) / Columns;

    public void Update(InputState input)
    {
        _tick++;
        if (_nope > 0)
            _nope--;

        var p1 = MenuInput.ForPlayer(input, 1);
        if (input.Back || p1.Back)
        {
            _game.ShowMainMenu();
            return;
        }

        int before = _selected;
        if (input.MenuLeft || p1.Left)
            _selected = OnCredits ? _selected : Math.Max(0, _selected - 1);
        if (input.MenuRight || p1.Right)
            _selected = OnCredits ? _selected : Math.Min(_endings.Count, _selected + 1);
        if (input.MenuDown || p1.Down)
            _selected = _selected + Columns < _endings.Count ? _selected + Columns : _endings.Count;
        if (input.MenuUp || p1.Up)
            _selected = OnCredits ? Math.Max(0, (Rows - 1) * Columns) : Math.Max(_selected % Columns, _selected - Columns);
        if (_selected != before)
            _assets.Sounds.Play("ui_move", 0.45f);

        if (input.Confirm || p1.Confirm)
            Open();
    }

    private void Open()
    {
        int back = _selected;
        if (OnCredits)
        {
            _assets.Sounds.Play("hit_heavy", 0.6f);
            _game.ShowScreen(new CreditsScreen(_game, () => _game.ShowScreen(new EndingsScreen(_game, back))));
            return;
        }

        var ending = _endings[_selected];
        if (!ending.Unlocked)
        {
            _nope = 12;
            _assets.Sounds.Play("block", 0.5f);
            return;
        }

        _assets.Sounds.Play("hit_heavy", 0.6f);
        _game.ShowScreen(new SceneScreen(_game, ending.Panels, (ending.Title, $"{Name(ending)}'S ENDING"),
            () => _game.ShowScreen(new EndingsScreen(_game, back))));
    }

    private string Name(EndingEntry ending) =>
        _assets.FindCharacter(ending.Fighter)?.Profile.ForgeName ?? ending.Fighter.ToUpperInvariant();

    private Vector2 CardAt(int index)
    {
        float rowWidth = Columns * CardWidth + (Columns - 1) * Gap;
        float left = (CherryForgeGame.CanvasWidth - rowWidth) / 2f;
        return new Vector2(left + index % Columns * (CardWidth + Gap), GridTop + index / Columns * RowHeight);
    }

    public void Draw(SpriteBatch batch)
    {
        var device = _game.GraphicsDevice;
        device.SetRenderTarget(null);
        device.Clear(ForgeColours.Obsidian);

        var small = _assets.SmallFont;
        var big = _assets.BigFont;
        var primitives = _assets.Primitives;
        int unlocked = _endings.Count(e => e.Unlocked);

        Begin(batch, SamplerState.LinearClamp);
        big.Draw(batch, "ENDINGS", new Vector2(60, 50), ForgeColours.Steel, 0.8f);
        small.Draw(batch, $"{unlocked} / {_endings.Count} unlocked", new Vector2(64, 118), ForgeColours.Ember * 0.85f, 0.8f);
        if (_endings.Count == 0)
            small.Draw(batch, "No endings yet - the Survival Circuit needs content/survival/survival.json.",
                new Vector2(64, GridTop), ForgeColours.Steel * 0.6f, 0.8f);
        batch.End();

        for (int i = 0; i < _endings.Count; i++)
            DrawCard(batch, _endings[i], CardAt(i), i == _selected);

        // the credits, centred under the grid
        Begin(batch, SamplerState.LinearClamp);
        float creditsY = GridTop + Rows * RowHeight + 10;
        var box = new Rectangle((int)(CherryForgeGame.CanvasWidth / 2f - 140), (int)creditsY, 280, 44);
        primitives.Rect(batch, box.X, box.Y, box.Width, box.Height, OnCredits ? ForgeColours.Molten * 0.2f : Color.Black * 0.4f);
        primitives.Outline(batch, box.X, box.Y, box.Width, box.Height, OnCredits ? ForgeColours.Molten : ForgeColours.Steel * 0.25f, 2);
        small.DrawCentred(batch, "CREDITS", new Vector2(box.Center.X, box.Center.Y), OnCredits ? ForgeColours.Steel : ForgeColours.Steel * 0.6f, 0.9f);

        small.Draw(batch, "Arrows choose   Enter watch   Esc back", new Vector2(40, CherryForgeGame.CanvasHeight - 34),
            ForgeColours.Steel * 0.45f, 0.72f);
        batch.End();
    }

    private void DrawCard(SpriteBatch batch, EndingEntry ending, Vector2 at, bool selected)
    {
        var small = _assets.SmallFont;
        var primitives = _assets.Primitives;
        float shake = selected && _nope > 0 ? MathF.Sin(_nope * 1.8f) * 5 : 0;
        var card = new Rectangle((int)(at.X + shake), (int)at.Y, (int)CardWidth, (int)CardHeight);

        Begin(batch, SamplerState.LinearClamp);
        primitives.Rect(batch, card.X, card.Y, card.Width, card.Height, Color.Black);
        var picture = ending.Unlocked && ending.Picture.Length > 0 ? _assets.Sprites.GetImage(ending.Picture) : null;
        if (picture != null)
            batch.Draw(picture, card, selected ? Color.White : Color.White * 0.7f);
        batch.End();

        // locked: the fighter's shape in the dark, nothing else
        var character = _assets.FindCharacter(ending.Fighter);
        if (!ending.Unlocked && character != null)
            DrawShadow(batch, character, new Vector2(card.Center.X, card.Bottom - 6));

        Begin(batch, SamplerState.LinearClamp);
        var edge = selected ? ForgeColours.Molten : ForgeColours.Steel * 0.2f;
        primitives.Outline(batch, card.X, card.Y, card.Width, card.Height, edge, selected ? 3 : 1);

        var title = ending.Unlocked ? ending.Title : "? ? ?";
        var titleColour = ending.Unlocked ? ForgeColours.Steel : ForgeColours.Steel * 0.4f;
        small.DrawCentred(batch, title, new Vector2(card.Center.X, card.Bottom + 20), selected ? titleColour : titleColour * 0.8f, 0.8f);
        var name = character?.Profile.ForgeName ?? ending.Fighter.ToUpperInvariant();
        var detail = ending.Unlocked ? name : selected ? $"clear the Circuit as {name}" : name;
        small.DrawCentred(batch, detail, new Vector2(card.Center.X, card.Bottom + 44), ForgeColours.Ember * (selected ? 0.9f : 0.5f), 0.62f);
        batch.End();
    }

    private void DrawShadow(SpriteBatch batch, Character character, Vector2 feet)
    {
        var shadow = new Color(44, 38, 40);
        var portrait = _assets.Portraits.PortraitImage(character);
        Begin(batch, portrait != null ? SamplerState.LinearClamp : FighterPortrait.SamplerFor(character));
        if (portrait != null)
        {
            float scale = (CardHeight - 14) / portrait.Height;
            batch.Draw(portrait, feet, null, shadow, 0f, new Vector2(portrait.Width / 2f, portrait.Height), scale,
                SpriteEffects.None, 0f);
        }
        else
        {
            _assets.Portraits.Draw(batch, character, 1, feet, 1.2f, _tick, false, shadow);
        }
        batch.End();
    }

    private void Begin(SpriteBatch batch, SamplerState sampler) =>
        batch.Begin(samplerState: sampler, transformMatrix: _game.CanvasTransform());
}
