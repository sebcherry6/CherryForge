using CherryForge.Core.Cns;
using CherryForge.Core.Numerics;

namespace CherryForge.Core.Fight;

// A character's movement constants in fixed-point, converted once when the fighter is made.
// CharacterConstants keeps the file's values as read; this is what the simulation actually uses.
internal sealed record FighterTuning
{
    public required Fix GroundBack { get; init; }
    public required Fix GroundFront { get; init; }
    public required Fix Height { get; init; }
    public required Fix WalkForward { get; init; }
    public required Fix WalkBack { get; init; }
    public required Fix RunForward { get; init; }
    public required Fix RunBackX { get; init; }
    public required Fix RunBackY { get; init; }
    public required Fix JumpY { get; init; }
    public required Fix JumpForwardX { get; init; }
    public required Fix JumpBackX { get; init; }
    public required Fix Gravity { get; init; }
    public required Fix StandFriction { get; init; }
    public required Fix CrouchFriction { get; init; }

    // scale turns the fighter's own pixels into stage units (see Fighter.Scale).
    // Frictions are fractions, not distances, so they stay as they are.
    public static FighterTuning From(CharacterConstants c, Fix scale) => new()
    {
        GroundBack = Fix.FromFloat(c.GroundBack) * scale,
        GroundFront = Fix.FromFloat(c.GroundFront) * scale,
        Height = Fix.FromFloat(c.Height) * scale,
        WalkForward = Fix.FromFloat(c.WalkForward) * scale,
        WalkBack = Fix.FromFloat(c.WalkBack) * scale,
        RunForward = Fix.FromFloat(c.RunForward) * scale,
        RunBackX = Fix.FromFloat(c.RunBackX) * scale,
        RunBackY = Fix.FromFloat(c.RunBackY) * scale,
        JumpY = Fix.FromFloat(c.JumpY) * scale,
        JumpForwardX = Fix.FromFloat(c.JumpForwardX) * scale,
        JumpBackX = Fix.FromFloat(c.JumpBackX) * scale,
        Gravity = Fix.FromFloat(c.Gravity) * scale,
        StandFriction = Fix.FromFloat(c.StandFriction),
        CrouchFriction = Fix.FromFloat(c.CrouchFriction)
    };
}
