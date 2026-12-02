namespace CherryForge.Core.Cns;

// One hit of a move (a "hits" entry in fighter.json). It switches on at ActivationElement
// (1 = as soon as the move starts) and stays on until it connects.
public sealed record HitDefinition
{
    public int ActivationElement { get; init; } = 1;

    public int Damage { get; init; }
    public int GuardDamage { get; init; }

    // H = can be blocked standing, L = crouching, A = in the air, M = H + L. Empty = can't be blocked.
    public string GuardFlag { get; init; } = "";

    // what the attack can hit: H/L/M as above, A = in the air, F = falling, D = lying down
    public string HitFlag { get; init; } = "MAF";

    public int AttackerPause { get; init; }
    public int DefenderPause { get; init; }

    public HitHeight GroundType { get; init; } = HitHeight.High;
    public HitStrength AnimType { get; init; } = HitStrength.Light;

    public int GroundHitTime { get; init; } = 12;
    public int GroundSlideTime { get; init; }

    // velocities are from the defender's point of view: negative x = pushed away from the attacker
    public float GroundVelocityX { get; init; }
    public float GroundVelocityY { get; init; }
    public float AirVelocityX { get; init; }
    public float AirVelocityY { get; init; }

    // knocks the opponent down instead of a normal stagger
    public bool Fall { get; init; }

    // a knockdown that bounces them off the edge of the screen and back towards the attacker (once)
    public bool WallBounce { get; init; }

    public bool CanBeGuarded(char stance) =>
        GuardFlag.Contains(stance) || (GuardFlag.Contains('M') && stance is 'H' or 'L');

    public bool CanHit(char stance) =>
        HitFlag.Contains(stance) || (HitFlag.Contains('M') && stance is 'H' or 'L');
}

public enum HitHeight { High, Low, Trip }

public enum HitStrength { Light, Medium, Hard, Up }
