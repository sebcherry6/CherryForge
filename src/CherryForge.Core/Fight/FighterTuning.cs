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

    public static FighterTuning From(CharacterConstants c) => new()
    {
        GroundBack = Fix.FromFloat(c.GroundBack),
        GroundFront = Fix.FromFloat(c.GroundFront),
        Height = Fix.FromFloat(c.Height),
        WalkForward = Fix.FromFloat(c.WalkForward),
        WalkBack = Fix.FromFloat(c.WalkBack),
        RunForward = Fix.FromFloat(c.RunForward),
        RunBackX = Fix.FromFloat(c.RunBackX),
        RunBackY = Fix.FromFloat(c.RunBackY),
        JumpY = Fix.FromFloat(c.JumpY),
        JumpForwardX = Fix.FromFloat(c.JumpForwardX),
        JumpBackX = Fix.FromFloat(c.JumpBackX),
        Gravity = Fix.FromFloat(c.Gravity),
        StandFriction = Fix.FromFloat(c.StandFriction),
        CrouchFriction = Fix.FromFloat(c.CrouchFriction)
    };
}
