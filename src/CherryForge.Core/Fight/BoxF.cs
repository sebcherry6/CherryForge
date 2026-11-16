namespace CherryForge.Core.Fight;

// A collision box in stage coordinates (y goes down, the ground is y = 0).
public readonly record struct BoxF(float Left, float Top, float Right, float Bottom)
{
    public bool Intersects(BoxF other) =>
        Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;

    // middle of the area where two boxes overlap - used as the spot for the hit spark
    public (float X, float Y) OverlapCentre(BoxF other) =>
        ((Math.Max(Left, other.Left) + Math.Min(Right, other.Right)) / 2,
         (Math.Max(Top, other.Top) + Math.Min(Bottom, other.Bottom)) / 2);
}
