using CherryForge.Core.Numerics;

namespace CherryForge.Core.Fight;

// A collision box in stage coordinates (y goes down, the ground is y = 0), in fixed-point.
public readonly record struct BoxF(Fix Left, Fix Top, Fix Right, Fix Bottom)
{
    public bool Intersects(BoxF other) =>
        Left < other.Right && other.Left < Right && Top < other.Bottom && other.Top < Bottom;

    // middle of the area where two boxes overlap - used as the spot for the hit spark
    public (Fix X, Fix Y) OverlapCentre(BoxF other) =>
        ((Fix.Max(Left, other.Left) + Fix.Min(Right, other.Right)) * Fix.Half,
         (Fix.Max(Top, other.Top) + Fix.Min(Bottom, other.Bottom)) * Fix.Half);
}
