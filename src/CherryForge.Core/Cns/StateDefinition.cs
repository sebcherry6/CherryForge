namespace CherryForge.Core.Cns;

// A [Statedef] from a CNS file, cut down to what CherryForge runs today:
// the animation, the starting velocity, power gain, the HitDefs, and PosAdd/VelSet steps.
// The full trigger/controller language comes later.
public sealed record StateDefinition
{
    public int Number { get; init; }

    // S = standing, C = crouching, A = in the air
    public char Type { get; init; } = 'S';

    // S/C = ground friction, A = gravity, N = neither
    public char Physics { get; init; } = 'N';

    public int? Anim { get; init; }
    public float? VelSetX { get; init; }
    public float? VelSetY { get; init; }
    public int PowerAdd { get; init; }

    public IReadOnlyList<HitDefinition> HitDefs { get; init; } = Array.Empty<HitDefinition>();
    public IReadOnlyList<AnimElemStep> Steps { get; init; } = Array.Empty<AnimElemStep>();

    public bool IsAttack => HitDefs.Count > 0;
}
