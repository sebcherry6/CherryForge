namespace CherryForge.Core.Air;

// A collision box from an AIR file, relative to the character's position (feet), facing right.
// Clsn1 boxes are attack boxes, Clsn2 boxes are where the character can be hit.
// AIR files write the corners in any order, so they're sorted when the box is made.
public readonly record struct ClsnBox(int Left, int Top, int Right, int Bottom)
{
    public static ClsnBox FromCorners(int x1, int y1, int x2, int y2) =>
        new(Math.Min(x1, x2), Math.Min(y1, y2), Math.Max(x1, x2), Math.Max(y1, y2));
}
