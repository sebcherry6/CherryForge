using CherryForge.Core.Air;
using CherryForge.Core.Editing;
using CherryForge.Desktop.Graphics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Editor;

// Drawing for the hitbox editor: the animation list on the left, the frame in the middle,
// the frame strip along the bottom and the details and keys on the right.
public sealed partial class EditorGame
{
    private const int StripCellWidth = 64;

    // the usual MUGEN colours, so anyone who's used Fighter Factory feels at home
    private static readonly Color HurtColour = new(70, 140, 255);
    private static readonly Color HitColour = new(255, 60, 60);

    private static readonly Color Panel = new(0x10, 0x10, 0x12);
    private static readonly Color CanvasBackground = new(0x22, 0x22, 0x26);

    private static readonly string[] KeyHelp =
    {
        "Up / Down        animation",
        "Left / Right     frame",
        "Space            play / stop",
        "1 / 2 / Tab      hurt or hit boxes",
        "Drag             draw a box",
        "Drag a box       move it",
        "Drag a corner    resize it",
        "Shift + arrows   nudge 1 pixel",
        "Delete           remove the box",
        "+ / -            frame ticks",
        "I                use the animation's boxes",
        "Ctrl+D           make these the default",
        "Ctrl+C / Ctrl+V  copy / paste boxes",
        "Ctrl+Z / Ctrl+Y  undo / redo",
        "Ctrl+S           save",
        "Wheel / R-drag   zoom / pan    F reset",
        "O                onion skin"
    };

    // which frame the strip starts at, so the current one is always in view
    private int StripFirstFrame
    {
        get
        {
            int visible = Math.Max(1, (StripArea.Width - 16) / StripCellWidth);
            return Math.Clamp(_frame - visible / 2, 0, Math.Max(0, FrameCount - visible));
        }
    }

    protected override void Draw(GameTime gameTime)
    {
        GraphicsDevice.Clear(ForgeColours.Obsidian);

        BeginBatch(SamplerState.PointClamp);
        DrawCanvas();
        _batch.End();

        // the panels go on top, covering anything big that spills out of the canvas
        BeginBatch(SamplerState.LinearClamp);
        DrawList();
        DrawStrip();
        DrawInfo();
        _batch.End();

        base.Draw(gameTime);
    }

    private void BeginBatch(SamplerState sampler) => _batch.Begin(samplerState: sampler);

    // ---- the frame itself ------------------------------------------------------------------

    private void DrawCanvas()
    {
        var area = CanvasArea;
        _primitives.Rect(_batch, area.X, area.Y, area.Width, area.Height, CanvasBackground);

        var origin = Origin;

        // a faint grid every 10 pixels when zoomed in enough to be useful
        if (_zoom >= 3f)
        {
            float step = 10 * _zoom;
            for (float x = origin.X % step; x < area.Right; x += step)
                if (x >= area.X) _primitives.Rect(_batch, x, area.Y, 1, area.Height, Color.White * 0.03f);
            for (float y = origin.Y % step; y < area.Bottom; y += step)
                if (y >= area.Y) _primitives.Rect(_batch, area.X, y, area.Width, 1, Color.White * 0.03f);
        }

        // the floor and the fighter's axis
        _primitives.Rect(_batch, area.X, origin.Y, area.Width, 1, ForgeColours.Steel * 0.35f);
        _primitives.Rect(_batch, origin.X, area.Y, 1, area.Height, ForgeColours.Steel * 0.15f);

        if (!HasFrame)
        {
            _font.DrawCentred(_batch, "This animation has no frames", area.Center.ToVector2(), ForgeColours.Steel * 0.6f, 0.8f);
            return;
        }

        if (_onionSkin && !_playing && FrameCount > 1)
            DrawSprite(origin, (_frame - 1 + FrameCount) % FrameCount, Color.White * 0.22f);

        DrawSprite(origin, _frame, Color.White);

        // the kind not being edited goes underneath and dimmer
        var other = _kind == BoxKind.Hurt ? BoxKind.Hit : BoxKind.Hurt;
        DrawBoxes(origin, other, active: false);
        DrawBoxes(origin, _kind, active: true);

        // a small cross where the fighter stands
        _primitives.Rect(_batch, origin.X - 6, origin.Y, 13, 1, ForgeColours.Molten);
        _primitives.Rect(_batch, origin.X, origin.Y - 6, 1, 13, ForgeColours.Molten);
    }

    private void DrawSprite(Vector2 origin, int frameIndex, Color tint)
    {
        var frame = _document.Frame(Animation, frameIndex);
        if (frame.Sprite.Length == 0)
            return; // an empty frame

        var sprite = _document.Sprite(frame.Sprite);
        var texture = sprite == null ? null : Texture(sprite.FilePath);
        if (sprite == null || texture == null)
        {
            _font.Draw(_batch, $"missing sprite \"{frame.Sprite}\"", origin + new Vector2(10, -30), HitColour, 0.7f);
            return;
        }

        // the axis sits on the fighter's position; a flipped frame mirrors round it, the same as the game does
        var axis = new Vector2(
            frame.FlipHorizontal ? texture.Width - sprite.AxisX : sprite.AxisX,
            frame.FlipVertical ? texture.Height - sprite.AxisY : sprite.AxisY);
        var effects = (frame.FlipHorizontal ? SpriteEffects.FlipHorizontally : SpriteEffects.None)
                    | (frame.FlipVertical ? SpriteEffects.FlipVertically : SpriteEffects.None);
        var position = origin + new Vector2(frame.OffsetX, frame.OffsetY) * _zoom;

        _batch.Draw(texture, position, null, tint, 0f, axis, _zoom, effects, 0f);
    }

    private void DrawBoxes(Vector2 origin, BoxKind kind, bool active)
    {
        var (boxes, inherited) = CurrentBoxes(kind);
        var colour = kind == BoxKind.Hurt ? HurtColour : HitColour;
        float strength = active ? 1f : 0.45f;

        for (int i = 0; i < boxes.Count; i++)
        {
            var rect = ScreenRect(origin, boxes[i]);
            bool selected = active && i == _selected;

            _primitives.Rect(_batch, rect.X, rect.Y, rect.Width, rect.Height, colour * (0.16f * strength));
            // boxes the frame borrows from its animation get a thinner, fainter outline
            _primitives.Outline(_batch, rect.X, rect.Y, rect.Width, rect.Height,
                selected ? ForgeColours.Ember : colour * (inherited ? 0.6f * strength : strength), selected ? 2 : 1);

            if (selected)
            {
                foreach (var corner in new[] { rect.Location, new Point(rect.Right, rect.Y), new Point(rect.X, rect.Bottom), new Point(rect.Right, rect.Bottom) })
                    _primitives.Rect(_batch, corner.X - 4, corner.Y - 4, 8, 8, ForgeColours.Ember);
            }
        }
    }

    private Rectangle ScreenRect(Vector2 origin, ClsnBox box) => new(
        (int)MathF.Round(origin.X + box.Left * _zoom),
        (int)MathF.Round(origin.Y + box.Top * _zoom),
        Math.Max(1, (int)MathF.Round((box.Right - box.Left) * _zoom)),
        Math.Max(1, (int)MathF.Round((box.Bottom - box.Top) * _zoom)));

    // ---- animation list ----------------------------------------------------------------------

    private void DrawList()
    {
        var area = ListArea;
        _primitives.Rect(_batch, area.X, area.Y, area.Width, area.Height, Panel);
        _primitives.Rect(_batch, area.Right - 1, area.Y, 1, area.Height, ForgeColours.Steel * 0.1f);

        _font.Draw(_batch, _document.Name.ToUpperInvariant(), new Vector2(16, 14), ForgeColours.Steel, 0.85f);

        int visibleRows = (area.Height - 60) / RowHeight;
        for (int row = 0; row < visibleRows; row++)
        {
            int index = row + _listScroll;
            if (index >= _animations.Count)
                break;

            float y = 48 + row * RowHeight;
            bool chosen = index == _animation;
            if (chosen)
            {
                _primitives.Rect(_batch, 0, y - 2, area.Width - 1, RowHeight, ForgeColours.Molten * 0.2f);
                _primitives.Rect(_batch, 0, y - 2, 3, RowHeight, ForgeColours.Molten);
            }

            var name = _animations[index];
            _font.Draw(_batch, Shorten(name, 22), new Vector2(16, y), chosen ? ForgeColours.Steel : ForgeColours.Steel * 0.6f, 0.68f);
            _font.DrawRightAligned(_batch, _document.FrameCount(name).ToString(), new Vector2(area.Width - 12, y),
                ForgeColours.Steel * 0.3f, 0.6f);
        }
    }

    // ---- frame strip -------------------------------------------------------------------------

    private void DrawStrip()
    {
        var area = StripArea;
        _primitives.Rect(_batch, area.X, area.Y, area.Width, area.Height, Panel);
        _primitives.Rect(_batch, area.X, area.Y, area.Width, 1, ForgeColours.Steel * 0.1f);

        if (!HasFrame)
            return;

        int first = StripFirstFrame;
        int loopStart = _document.LoopStart(Animation);
        int visible = (area.Width - 16) / StripCellWidth;

        for (int i = first; i < Math.Min(FrameCount, first + visible); i++)
        {
            float x = area.X + 8 + (i - first) * StripCellWidth;
            float y = area.Y + 14;
            bool chosen = i == _frame;
            var frame = _document.Frame(Animation, i);

            _primitives.Rect(_batch, x, y, StripCellWidth - 6, 66, chosen ? ForgeColours.Molten * 0.25f : Color.White * 0.04f);
            if (chosen)
                _primitives.Outline(_batch, x, y, StripCellWidth - 6, 66, ForgeColours.Molten, 2);

            _font.DrawCentred(_batch, (i + 1).ToString(), new Vector2(x + (StripCellWidth - 6) / 2f, y + 14), ForgeColours.Steel, 0.8f);
            _font.DrawCentred(_batch, frame.Ticks < 0 ? "hold" : $"{frame.Ticks}t", new Vector2(x + (StripCellWidth - 6) / 2f, y + 38),
                ForgeColours.Steel * 0.5f, 0.6f);

            // a little dot for frames with boxes of their own, and a mark on the loop start
            if (!_document.Boxes(Animation, i, BoxKind.Hurt).Inherited)
                _primitives.Rect(_batch, x + 6, y + 56, 6, 4, HurtColour);
            if (_document.Boxes(Animation, i, BoxKind.Hit).Boxes.Count > 0)
                _primitives.Rect(_batch, x + 14, y + 56, 6, 4, HitColour);
            if (i == loopStart && loopStart > 0)
                _font.Draw(_batch, "loop", new Vector2(x + 26, y + 52), ForgeColours.Ember * 0.8f, 0.45f);
        }
    }

    // ---- details and keys --------------------------------------------------------------------

    private void DrawInfo()
    {
        var area = InfoArea;
        _primitives.Rect(_batch, area.X, area.Y, area.Width, area.Height, Panel);
        _primitives.Rect(_batch, area.X, area.Y, 1, area.Height, ForgeColours.Steel * 0.1f);

        float x = area.X + 16;
        float y = 14;
        void Line(string text, Color colour, float scale = 0.68f, float gap = 22)
        {
            _font.Draw(_batch, text, new Vector2(x, y), colour, scale);
            y += gap;
        }

        Line(Shorten(Animation, 26), ForgeColours.Steel, 0.85f, 28);

        if (HasFrame)
        {
            var frame = _document.Frame(Animation, _frame);
            Line($"Frame {_frame + 1} of {FrameCount}{(_playing ? "   playing" : "")}", ForgeColours.Steel * 0.8f);
            Line($"Sprite  {(frame.Sprite.Length > 0 ? Shorten(frame.Sprite, 24) : "(empty)")}", ForgeColours.Steel * 0.6f);
            if (frame.Clean.Length > 0)
                Line($"Gore off  {Shorten(frame.Clean, 22)}", ForgeColours.Steel * 0.6f);
            Line($"Ticks   {(frame.Ticks < 0 ? "hold forever" : frame.Ticks.ToString())}", ForgeColours.Steel * 0.6f);
            if (frame.OffsetX != 0 || frame.OffsetY != 0)
                Line($"Offset  {frame.OffsetX}, {frame.OffsetY}", ForgeColours.Steel * 0.6f);
            y += 8;

            var (boxes, inherited) = CurrentBoxes(_kind);
            var colour = _kind == BoxKind.Hurt ? HurtColour : HitColour;
            Line(_kind == BoxKind.Hurt ? "HURT BOXES  (where it can be hit)" : "HIT BOXES  (what hits the opponent)", colour, 0.68f, 22);
            if (inherited)
                Line(boxes.Count > 0 ? "from the animation - edit to give this frame its own" : "none", ForgeColours.Steel * 0.45f, 0.6f);

            for (int i = 0; i < Math.Min(boxes.Count, 8); i++)
            {
                var box = boxes[i];
                Line($"{(i == _selected ? ">" : " ")} [{box.Left}, {box.Top}, {box.Right}, {box.Bottom}]",
                    i == _selected ? ForgeColours.Ember : ForgeColours.Steel * 0.7f, 0.62f, 20);
            }
            if (boxes.Count > 8)
                Line($"  and {boxes.Count - 8} more", ForgeColours.Steel * 0.45f, 0.6f);
        }

        y += 12;
        if (_document.IsDirty)
            Line("Unsaved changes", ForgeColours.Molten, 0.68f);
        if (_statusTime > 0)
        {
            foreach (var part in Wrap(_status, 40))
                Line(part, ForgeColours.Ember, 0.6f, 20);
        }

        // keys along the bottom of the panel
        float keysTop = area.Height - KeyHelp.Length * 19 - 14;
        for (int i = 0; i < KeyHelp.Length; i++)
            _font.Draw(_batch, KeyHelp[i], new Vector2(x, keysTop + i * 19), ForgeColours.Steel * 0.45f, 0.56f);
    }

    private static string Shorten(string text, int length) =>
        text.Length <= length ? text : text[..(length - 3)] + "...";

    // breaks a message into lines on spaces so it fits the panel
    private static IEnumerable<string> Wrap(string text, int width)
    {
        var line = "";
        foreach (var word in text.Split(' '))
        {
            if (line.Length > 0 && line.Length + word.Length + 1 > width)
            {
                yield return line;
                line = "";
            }
            line = line.Length == 0 ? word : line + " " + word;
        }
        if (line.Length > 0)
            yield return line;
    }
}
