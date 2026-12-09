namespace CherryForge.Core.Cns;

// A [Statedef] from a CNS file, cut down to what CherryForge runs today:
// the animation, the starting velocity, power gain, the HitDefs, and PosAdd/VelSet steps.
// The full trigger/controller language comes later.
public sealed record StateDefinition
{
    public int Number { get; init; }

    // the move's name in fighter.json ("breaker", "stand-x"); empty for MUGEN states
    public string Name { get; init; } = "";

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

    // CherryForge's own move abilities (MUGEN does these with controllers we don't run)
    // ticks the whole fight freezes when the move starts - the dramatic pause before a Heartfire
    public int SuperPause { get; init; }
    public BuffDefinition? Buff { get; init; }
    public CounterDefinition? Counter { get; init; }
    public FinishDefinition? Finish { get; init; }
    public GrabDefinition? Grab { get; init; }
    public ProjectileDefinition? Projectile { get; init; }
    public ArmourDefinition? Armour { get; init; }

    // a Heartfire or Meltdown that plays out as a scripted sequence once it lands
    public CinematicDefinition? Cinematic { get; init; }

    public bool IsAttack => HitDefs.Count > 0;
}
