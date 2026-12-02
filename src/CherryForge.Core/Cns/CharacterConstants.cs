namespace CherryForge.Core.Cns;

// A fighter's stats: life, meter, size, speeds and physics, in the classic 320x240 units
// (fighter.json's "stats" are scaled to these). The defaults are sensible middleweight values,
// so a fighter that leaves something out still behaves.
public sealed record CharacterConstants
{
    public int Life { get; init; } = 1000;
    public int MaxPower { get; init; } = 3000;
    public int Attack { get; init; } = 100;
    public int Defence { get; init; } = 100;

    public float GroundBack { get; init; } = 15;
    public float GroundFront { get; init; } = 16;
    public float Height { get; init; } = 60;

    public float WalkForward { get; init; } = 2.4f;
    public float WalkBack { get; init; } = -2.2f;
    public float RunForward { get; init; } = 4.6f;
    public float RunBackX { get; init; } = -4.5f;
    public float RunBackY { get; init; } = -3.8f;
    public float JumpY { get; init; } = -8.4f;
    public float JumpForwardX { get; init; } = 2.5f;
    public float JumpBackX { get; init; } = -2.55f;

    public float Gravity { get; init; } = 0.44f;
    public float StandFriction { get; init; } = 0.85f;
    public float CrouchFriction { get; init; } = 0.82f;
}
