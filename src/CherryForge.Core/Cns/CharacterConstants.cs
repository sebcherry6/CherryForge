using CherryForge.Core.Text;

namespace CherryForge.Core.Cns;

// The [Data], [Size], [Velocity] and [Movement] groups at the top of a character's CNS file.
// Defaults are KFM's values, so a character that leaves something out still behaves sensibly.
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

    public static CharacterConstants FromCns(IniFile cns)
    {
        var data = cns.FindOrEmpty("Data");
        var size = cns.FindOrEmpty("Size");
        var velocity = cns.FindOrEmpty("Velocity");
        var movement = cns.FindOrEmpty("Movement");
        var d = new CharacterConstants();

        var runBack = velocity.GetFloats("run.back", 2, float.NaN);
        var jumpNeutral = velocity.GetFloats("jump.neu", 2, float.NaN);

        return new CharacterConstants
        {
            Life = data.GetInt("life", d.Life),
            MaxPower = data.GetInt("power", d.MaxPower),
            Attack = data.GetInt("attack", d.Attack),
            Defence = Math.Max(1, data.GetInt("defence", d.Defence)),

            GroundBack = size.GetFloat("ground.back", d.GroundBack),
            GroundFront = size.GetFloat("ground.front", d.GroundFront),
            Height = size.GetFloat("height", d.Height),

            WalkForward = velocity.GetFloat("walk.fwd", d.WalkForward),
            WalkBack = velocity.GetFloat("walk.back", d.WalkBack),
            RunForward = velocity.GetFloat("run.fwd", d.RunForward),
            RunBackX = float.IsNaN(runBack[0]) ? d.RunBackX : runBack[0],
            RunBackY = float.IsNaN(runBack[1]) ? d.RunBackY : runBack[1],
            JumpY = float.IsNaN(jumpNeutral[1]) ? d.JumpY : jumpNeutral[1],
            JumpForwardX = velocity.GetFloat("jump.fwd", d.JumpForwardX),
            JumpBackX = velocity.GetFloat("jump.back", d.JumpBackX),

            Gravity = movement.GetFloat("yaccel", d.Gravity),
            StandFriction = movement.GetFloat("stand.friction", d.StandFriction),
            CrouchFriction = movement.GetFloat("crouch.friction", d.CrouchFriction)
        };
    }
}
