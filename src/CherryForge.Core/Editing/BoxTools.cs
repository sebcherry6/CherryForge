using CherryForge.Core.Air;

namespace CherryForge.Core.Editing;

// hurt = where the fighter can be hit (MUGEN's Clsn2), hit = what hits the opponent (Clsn1)
public enum BoxKind
{
    Hurt,
    Hit
}

// which part of a box the mouse grabbed
public enum BoxHandle
{
    None,
    Body,
    TopLeft,
    TopRight,
    BottomLeft,
    BottomRight
}

// The maths behind dragging boxes around in the hitbox editor. Everything is in fighter
// coordinates: pixels from the feet, x forward, y down.
public static class BoxTools
{
    // the box under a point, checking the last one first because it's drawn on top. -1 if none.
    public static int Find(IReadOnlyList<ClsnBox> boxes, float x, float y)
    {
        for (int i = boxes.Count - 1; i >= 0; i--)
        {
            var box = boxes[i];
            if (x >= box.Left && x <= box.Right && y >= box.Top && y <= box.Bottom)
                return i;
        }
        return -1;
    }

    // a corner if the point is within reach of one, the body if it's inside, otherwise nothing
    public static BoxHandle HandleAt(ClsnBox box, float x, float y, float reach)
    {
        bool left = MathF.Abs(x - box.Left) <= reach;
        bool right = MathF.Abs(x - box.Right) <= reach;
        bool top = MathF.Abs(y - box.Top) <= reach;
        bool bottom = MathF.Abs(y - box.Bottom) <= reach;

        if (top && left) return BoxHandle.TopLeft;
        if (top && right) return BoxHandle.TopRight;
        if (bottom && left) return BoxHandle.BottomLeft;
        if (bottom && right) return BoxHandle.BottomRight;

        bool inside = x >= box.Left && x <= box.Right && y >= box.Top && y <= box.Bottom;
        return inside ? BoxHandle.Body : BoxHandle.None;
    }

    public static ClsnBox Move(ClsnBox box, int dx, int dy) =>
        new(box.Left + dx, box.Top + dy, box.Right + dx, box.Bottom + dy);

    // drag one corner to (x, y) while the opposite corner stays put.
    // Dragging past the other side just flips the box round instead of making it inside out.
    public static ClsnBox DragCorner(ClsnBox box, BoxHandle corner, int x, int y) => corner switch
    {
        BoxHandle.TopLeft => ClsnBox.FromCorners(x, y, box.Right, box.Bottom),
        BoxHandle.TopRight => ClsnBox.FromCorners(box.Left, y, x, box.Bottom),
        BoxHandle.BottomLeft => ClsnBox.FromCorners(x, box.Top, box.Right, y),
        BoxHandle.BottomRight => ClsnBox.FromCorners(box.Left, box.Top, x, y),
        _ => box
    };
}
