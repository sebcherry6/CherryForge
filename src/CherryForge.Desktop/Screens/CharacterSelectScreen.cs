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

    private static readonly Color P2Colour = new(80, 170, 255);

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
    private readonly long[] _pickedAt = new long[2]; // the tick each side picked, for their intro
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
        // the fighters' 3D models come in one a frame, so the screen never stalls loading them all at once
        foreach (var entry in _roster)
        {
            if (entry.Character is { } fighter && !_assets.Models.IsLoaded(fighter.Id))
            {
                _assets.Models.Preload(fighter.Id);
                break;
            }
        }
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
                _pickedAt[side] = _tick;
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

        var transform = _game.CanvasTransform();
        var small = _assets.SmallFont;
        var big = _assets.BigFont;
        var comic = _assets.Comic;
        var metal = _assets.Metal;
        float w = CherryForgeGame.CanvasWidth, h = CherryForgeGame.CanvasHeight;

        // the bay: near black, an LED grid coming up off the floor, cold light falling from above, and a pool
        // of each side's colour behind their fighter
        comic.Begin(transform);
        comic.Quad(new(0, 0), new(w, 0), new(w, h), new(0, h), new Color(14, 16, 21), new Color(14, 16, 21), new Color(5, 6, 8), new Color(5, 6, 8));
        comic.Halftone(0, h - 260, w, 260, 12, 3.2f, MathHelper.PiOver2, new Color(40, 60, 80) * 0.35f);
        comic.SpeedLines(new Vector2(w / 2, -60), 60, 900, 40, _tick * 0.0005f, new Color(60, 90, 130) * 0.22f, 0.03f);
        for (int side = 0; side < 2; side++)
        {
            if (!SideShown(side))
                continue;
            var pool = SideColour(side) * (0.16f + _picked[side] / 30f * 0.25f);
            var centre = new Vector2(SideX(side), h - 250);
            for (int i = 0; i < 40; i++)
            {
                float a0 = i * MathF.Tau / 40, a1 = (i + 1) * MathF.Tau / 40;
                comic.Triangle(centre, centre + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * 260, centre + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * 260,
                    pool, Color.Transparent, Color.Transparent);
            }
        }
        comic.Flush();

        // ---- the metal: title plates, the cards, the platforms the two fighters stand on ----
        metal.Begin(transform);
        TitlePlates(metal);
        CardBacks(metal);
        Platform(metal, 0);
        Platform(metal, 1);
        metal.Flush();

        // ---- the fighters themselves, in 3D ----
        bool[] sideless = { false, false };
        _spriteCards.Clear();
        for (int side = 0; side < 2; side++)
            sideless[side] = !DrawFighter(side, transform);
        DrawBusts(transform);

        // ---- in front of them: the cards' name bands, the cursors, READY ----
        metal.Begin(transform);
        CardFronts(metal);
        Cursors(metal);
        ReadyPlate(metal, 0);
        ReadyPlate(metal, 1);
        metal.Flush();

        // ---- the words ----
        Begin(batch, SamplerState.LinearClamp);
        ComicText.Extruded(batch, big, "CHOOSE YOUR FIGHTER", new Vector2(w / 2, 58), ForgeColours.Steel, new Color(200, 10, 20), 0.9f, depth: 5, ink: 3);
        small.DrawCentred(batch, ModeName(), new Vector2(w / 2, 109), ForgeColours.Steel * 0.85f, 0.72f);
        DrawSideWords(batch, 0);
        DrawSideWords(batch, 1);
        small.DrawCentred(batch, Hint(), new Vector2(w / 2f, h - 30), ForgeColours.Steel * 0.5f, 0.72f);
        batch.End();

        // anyone without a 3D model: their sprite, the way it used to be
        DrawSprites(batch, sideless);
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

    private static readonly Color P1Colour = new(255, 120, 44);

    private static Color SideColour(int side) => side == 0 ? P1Colour : P2Colour;

    // where each side's fighter stands
    private static float SideX(int side) => side == 0 ? 190 : CherryForgeGame.CanvasWidth - 190;
    private const float FloorY = 672;
    private const float FighterHeight = 370;

    private static Vector2 V(float x, float y) => new(x, y);

    // ---- the title ----

    private void TitlePlates(MetalUi metal)
    {
        float cx = CherryForgeGame.CanvasWidth / 2f;
        var red = new Color(255, 40, 48);
        // a long bar with pointed ends behind the title, red lines along it, and a smaller plate for the mode
        metal.Prism(new[] { V(cx - 350, 58), V(cx - 320, 32), V(cx + 320, 32), V(cx + 350, 58), V(cx + 320, 84), V(cx - 320, 84) }, 14, 4, MetalUi.GunmetalDark);
        foreach (float y in new[] { 37f, 77f })
        {
            var line = new[] { V(cx - 305, y), V(cx + 305, y), V(cx + 305, y + 2), V(cx - 305, y + 2) };
            metal.Fill(line, -14.5f, red * 0.85f);
            metal.Halo(line, -15f, 8, red * 0.25f);
        }
        metal.Prism(MetalUi.Chamfered(cx - 200, 96, 400, 26, 7), 8, 2.5f, MetalUi.Gunmetal);
    }

    // ---- the grid of cards ----

    private Rectangle CardRect(int index) => new(
        GridLeft + index % Columns * (CardWidth + Gap),
        GridTop + index / Columns * (CardHeight + Gap),
        CardWidth, CardHeight);

    private bool Hovered(int i) => _cursor[0] == i || (SideShown(1) && _cursor[1] == i);

    // a card, lifted and brought forward when a cursor's on it (and jolted as the cursor lands): where it
    // is, and the z of its face
    private (Rectangle Rect, float Face) CardBox(int i)
    {
        var card = CardRect(i);
        bool hovered = Hovered(i);
        int jolt = hovered ? Math.Max(_cursor[0] == i ? _moved[0] : 0, _cursor[1] == i ? _moved[1] : 0) : 0;
        card.Offset(0, -(hovered ? 4 : 0) - jolt / 2);
        return (card, hovered ? -16f : -8f);
    }

    // the window the fighter shows through
    private static Rectangle Window(Rectangle card) => new(card.X + 7, card.Y + 7, card.Width - 14, card.Height - 34);

    private void CardBacks(MetalUi metal)
    {
        for (int i = 0; i < _roster.Count; i++)
        {
            var entry = _roster[i];
            var (card, face) = CardBox(i);
            bool hovered = Hovered(i);
            var plate = entry.IsLocked ? new Color(24, 26, 30) : hovered ? new Color(62, 68, 78) : new Color(40, 44, 51);
            float back = face + 8;
            metal.Prism(MetalUi.Chamfered(card.X, card.Y, card.Width, card.Height, 8), 8, 2.5f, plate, back);
            float glass = metal.Well(MetalUi.Chamfered(card.X + 5, card.Y + 5, card.Width - 10, card.Height - 30, 5), face, 4, 2,
                MetalUi.Wall, new Color(8, 10, 13));
            // the one you're on is lit from below, in the colour of whoever's on it
            if (hovered && !entry.IsLocked)
            {
                var colour = _cursor[0] == i ? P1Colour : P2Colour;
                var win = Window(card);
                float mid = win.Y + win.Height * 0.35f;
                metal.Fill(new[] { V(win.X, mid), V(win.Right, mid), V(win.Right, win.Bottom), V(win.X, win.Bottom) }, glass,
                    Color.Transparent, Color.Transparent, colour * 0.45f, colour * 0.45f);
            }
        }
    }

    // each fighter's head and shoulders in their card, standing in their stance
    private void DrawBusts(Matrix transform)
    {
        var models = _assets.Models;
        for (int i = 0; i < _roster.Count; i++)
        {
            var character = _roster[i].Character;
            if (character == null)
                continue;
            if (!models.IsLoaded(character.Id))
                continue; // still loading - Update brings them in one a frame
            var (card, face) = CardBox(i);
            bool hovered = Hovered(i);
            var win = Window(card);
            // the window as it lands on the screen at the card's depth
            var topLeft = CanvasCamera.Project(new Vector3(win.X, win.Y, face));
            var bottomRight = CanvasCamera.Project(new Vector3(win.Right, win.Bottom, face));
            var only = new Rectangle((int)topLeft.X, (int)topLeft.Y, (int)(bottomRight.X - topLeft.X), (int)(bottomRight.Y - topLeft.Y));
            const float height = 250;
            var feet = new Vector3(card.Center.X, card.Y + 12 + height, face - 20);
            var colour = _cursor[0] == i ? P1Colour : P2Colour;
            var tint = hovered ? Color.White : new Color(120, 118, 122);
            if (!models.DrawShowcase(character.Id, "stand", _tick / 60f + i * 0.37f, true, transform, feet, height,
                    -MathHelper.PiOver2 + 0.45f, hovered ? colour : new Color(70, 90, 120), tint, only))
                _spriteCards.Add(i);
        }
    }

    private readonly List<int> _spriteCards = new();

    private void CardFronts(MetalUi metal)
    {
        var small = _assets.SmallFont;
        for (int i = 0; i < _roster.Count; i++)
        {
            var entry = _roster[i];
            var (card, face) = CardBox(i);
            bool hovered = Hovered(i);
            // the name band along the bottom, in front of the fighter's chest
            var band = new[] { V(card.X + 4, card.Bottom - 25), V(card.Right - 4, card.Bottom - 25), V(card.Right - 4, card.Bottom - 4), V(card.X + 4, card.Bottom - 4) };
            metal.Prism(band, 3, 1, entry.IsLocked ? new Color(22, 24, 28) : hovered ? new Color(56, 62, 72) : MetalUi.GunmetalDark, face);
            var words = entry.IsLocked ? ForgeColours.Steel * 0.3f : hovered ? Color.White : ForgeColours.Steel * 0.85f;
            metal.Text(small, Shorten(entry.Name, 11), V(card.Center.X, card.Bottom - 23), 0.62f, words, face - 3.2f, MetalUi.Align.Centre);
            if (entry.IsLocked)
                metal.Text(_assets.BigFont, "?", V(card.Center.X, card.Y + 26), 1.1f, ForgeColours.Steel * 0.14f, face - 0.5f, MetalUi.Align.Centre);
        }
    }

    // cursors: a lit frame round the card, P1 molten and P2 blue (inset if they're on the same card), with a tag
    private void Cursors(MetalUi metal)
    {
        var small = _assets.SmallFont;
        for (int side = 1; side >= 0; side--)
        {
            if (!SideShown(side))
                continue;
            var (card, face) = CardBox(_cursor[side]);
            int inset = side == 1 && _cursor[0] == _cursor[1] ? 5 : 0;
            var colour = SideColour(side);
            bool chosen = _chosen[side] != null;
            float pulse = chosen ? 1f : 0.65f + 0.35f * MathF.Sin(_tick * 0.15f);
            float t = chosen ? 4 : 3;
            float l = card.X - 3 + inset, r = card.Right + 3 - inset, top = card.Y - 3 + inset, b = card.Bottom + 3 - inset;
            float z = face - 1f;
            var lit = colour * pulse;
            metal.Fill(new[] { V(l - t, top - t), V(r + t, top - t), V(r + t, top), V(l - t, top) }, z, lit);
            metal.Fill(new[] { V(l - t, b), V(r + t, b), V(r + t, b + t), V(l - t, b + t) }, z, lit);
            metal.Fill(new[] { V(l - t, top), V(l, top), V(l, b), V(l - t, b) }, z, lit);
            metal.Fill(new[] { V(r, top), V(r + t, top), V(r + t, b), V(r, b) }, z, lit);
            metal.Halo(new[] { V(l - t, top - t), V(r + t, top - t), V(r + t, b + t), V(l - t, b + t) }, z - 0.5f, 12, colour * (0.35f * pulse));
            // the tag, on a little plate off the top corner
            string tag = SideTag(side);
            float tagWidth = small.Measure(tag, 0.6f).X + 12;
            float tagX = side == 0 ? l - t : r + t - tagWidth;
            metal.Prism(MetalUi.Chamfered(tagX, top - t - 15, tagWidth, 15, 3), 3, 1, MetalUi.Gunmetal, z);
            metal.Text(small, tag, V(tagX + 6, top - t - 15), 0.6f, colour, z - 3.2f);
        }
    }

    // ---- each side: a platform, the fighter on it, their details ----

    private void Platform(MetalUi metal, int side)
    {
        if (!SideShown(side))
            return;
        var colour = SideColour(side);
        float flare = _picked[side] / 30f;
        float pulse = 0.75f + 0.25f * MathF.Sin(_tick * 0.08f + side);
        // laid flat on the floor: turned a quarter about x, so its face points up
        metal.World = Matrix.CreateRotationX(-MathHelper.PiOver2) * Matrix.CreateTranslation(SideX(side), FloorY, 0f);
        metal.Prism(MetalUi.Hexagon(Vector2.Zero, 120, pointy: false), 12, 4, MetalUi.GunmetalDark);
        // a lit ring round its top
        var outer = MetalUi.Hexagon(Vector2.Zero, 104, pointy: false);
        var inner = MetalUi.Hexagon(Vector2.Zero, 99, pointy: false);
        var ring = colour * (pulse + flare);
        for (int i = 0; i < 6; i++)
            metal.Fill(new[] { inner[i], inner[(i + 1) % 6], outer[(i + 1) % 6], outer[i] }, -12.3f, ring);
        metal.Halo(outer, -12.4f, 14 + flare * 20, colour * (0.35f + flare * 0.4f));
        metal.World = Matrix.Identity;
    }

    // the fighter, big, on their platform - false if they've no 3D model (or no fighter at all)
    private bool DrawFighter(int side, Matrix transform)
    {
        if (!SideShown(side))
            return true;
        var entry = _chosen[side] ?? _roster[_cursor[side]];
        var character = entry.Character;
        if (character == null)
            return true; // a locked slot: just the "?"
        bool left = side == 0;
        bool chosen = _chosen[side] != null;
        // picked: they go into their intro once and hold the end of it; until then, their stance
        string clip = chosen ? "intro" : "stand";
        float seconds = chosen ? (_tick - _pickedAt[side]) / 60f : _tick / 60f;
        float yaw = left ? -MathHelper.PiOver2 + 0.6f : -MathHelper.PiOver2 - 0.6f;
        var rim = Color.Lerp(SideColour(side), Color.White, _picked[side] / 30f * 0.6f);
        return _assets.Models.DrawShowcase(character.Id, clip, seconds, !chosen, transform, new Vector3(SideX(side), FloorY - 12, 0f),
            FighterHeight, yaw, rim, Color.White);
    }

    private void ReadyPlate(MetalUi metal, int side)
    {
        if (!SideShown(side) || _chosen[side] == null)
            return;
        float pop = 1f + _picked[side] * 0.02f;
        float x = SideX(side), w = 200 * pop, h = 40 * pop, y = FloorY - 90;
        var colour = SideColour(side);
        metal.Prism(new[] { V(x - w / 2 - 14, y), V(x - w / 2, y - h / 2), V(x + w / 2, y - h / 2), V(x + w / 2 + 14, y), V(x + w / 2, y + h / 2), V(x - w / 2, y + h / 2) },
            10, 3, MetalUi.GunmetalDark, -30f);
        var line = new[] { V(x - w / 2 + 8, y + h / 2 - 7), V(x + w / 2 - 8, y + h / 2 - 7), V(x + w / 2 - 8, y + h / 2 - 5), V(x - w / 2 + 8, y + h / 2 - 5) };
        metal.Fill(line, -40.5f, colour);
        metal.Halo(line, -41f, 10, colour * 0.4f);
        var at = CanvasCamera.Project(new Vector3(x, y, -40f));
        _readyAt[side] = at;
    }

    private readonly Vector2[] _readyAt = new Vector2[2];

    // in 1 player modes the opponent's cursor only appears once you've picked
    // and in the Survival Circuit there isn't one
    private bool SideShown(int side) => side == 0 || (_mode != GameMode.Survival && (TwoPlayers || _chosen[0] != null));

    private string SideTag(int side) => side == 0 ? (_mode == GameMode.Watch ? "CPU 1" : "P1")
        : TwoPlayers ? "P2" : _mode == GameMode.Watch ? "CPU 2" : _mode == GameMode.Training ? "DUMMY" : "CPU";

    private void DrawSideWords(SpriteBatch batch, int side)
    {
        if (!SideShown(side))
            return;

        var small = _assets.SmallFont;
        var big = _assets.BigFont;
        var entry = _chosen[side] ?? _roster[_cursor[side]];
        bool left = side == 0;
        float edge = left ? 40 : CherryForgeGame.CanvasWidth - 40;
        var colour = SideColour(side);

        void Text(BitmapFont font, string text, float y, Color c, float scale)
        {
            if (left)
                font.Draw(batch, text, new Vector2(edge, y), c, scale);
            else
                font.DrawRightAligned(batch, text, new Vector2(edge, y), c, scale);
        }

        Text(small, SideTag(side), 138, colour, 0.8f);
        // the name in chrome
        var nameSize = big.Measure(entry.Name, 0.78f);
        var nameCentre = new Vector2(left ? edge + nameSize.X / 2 : edge - nameSize.X / 2, 160 + nameSize.Y / 2);
        ComicText.Extruded(batch, big, entry.Name, nameCentre, ForgeColours.Steel, colour, 0.78f, depth: 4, ink: 2);

        var character = entry.Character;
        var profile = character?.Profile;
        var subtitle = profile is { RealName.Length: > 0 } ? $"{profile.RealName}  -  {entry.Style}" : entry.Style;
        Text(small, subtitle, 206, ForgeColours.Steel * 0.7f, 0.7f);

        if (profile is { Bio.Length: > 0 })
        {
            float y = 232;
            foreach (var line in TextWrap.Lines(small, profile.Bio, 300, 0.62f).Take(3))
            {
                Text(small, line, y, ForgeColours.Steel * 0.55f, 0.62f);
                y += 18;
            }
        }

        if (character == null)
            big.DrawCentred(batch, "?", new Vector2(SideX(side), 500), ForgeColours.Steel * 0.1f, 3.2f);

        // the Circuit: your best with this fighter, and whether they've beaten Crucible
        if (_mode == GameMode.Survival && character != null)
        {
            var settings = _game.Settings;
            int best = settings.SurvivalBest.GetValueOrDefault(character.Id);
            bool cleared = settings.SurvivalCleared.Contains(character.Id);
            Text(small, best > 0 ? $"BEST  {best:N0}" : "NO RUNS YET", 296, ForgeColours.Ember, 0.8f);
            if (cleared)
                Text(small, "CIRCUIT CLEARED", 320, ForgeColours.Molten, 0.7f);
        }

        if (_chosen[side] != null)
        {
            float pop = 1f + _picked[side] * 0.02f;
            ComicText.Extruded(batch, big, "READY", _readyAt[side] + new Vector2(0, -3), Color.White, colour, 0.62f * pop, depth: 4, ink: 2);
        }
        else if (_locked[side] > 0)
            Text(small, "COMING SOON", CherryForgeGame.CanvasHeight - 110, ForgeColours.Ember, 0.9f);
    }

    // fighters without a 3D model (none of the launch roster, but anyone added later) are drawn the old way:
    // their sprite standing in the card, and big on their side
    private void DrawSprites(SpriteBatch batch, bool[] sideless)
    {
        foreach (int i in _spriteCards)
        {
            var character = _roster[i].Character!;
            var (card, _) = CardBox(i);
            Begin(batch, FighterPortrait.SamplerFor(character));
            _assets.Portraits.Draw(batch, character, 1, new Vector2(card.Center.X, card.Bottom - 26), 1.2f, _tick, false,
                Hovered(i) ? Color.White : new Color(110, 100, 100));
            batch.End();
        }
        for (int side = 0; side < 2; side++)
        {
            if (!sideless[side])
                continue;
            var character = (_chosen[side] ?? _roster[_cursor[side]]).Character;
            if (character == null)
                continue;
            bool left = side == 0;
            var feet = new Vector2(SideX(side), FloorY - 14);
            var portrait = _assets.Portraits.PortraitImage(character);
            Begin(batch, portrait != null ? SamplerState.LinearClamp : FighterPortrait.SamplerFor(character));
            if (portrait != null)
            {
                float scale = FighterHeight / portrait.Height;
                batch.Draw(portrait, feet, null, Color.White, 0f, new Vector2(portrait.Width / 2f, portrait.Height), scale,
                    left ? SpriteEffects.None : SpriteEffects.FlipHorizontally, 0f);
            }
            else
            {
                int palette = side == 1 && _chosen[0]?.Character == character ? 2 : 1;
                _assets.Portraits.Draw(batch, character, palette, feet, 3.9f, _tick, faceLeft: !left, Color.White);
            }
            batch.End();
        }
    }

    private static string Shorten(string text, int length) =>
        text.Length <= length ? text : text[..(length - 2)] + "..";
}
