using CherryForge.Core.Text;

namespace CherryForge.Core.Cns;

// The parts of a CNS HitDef controller CherryForge uses so far.
// A HitDef switches on at ActivationElement (1 = as soon as the state starts) and stays on until it hits.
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

    public static HitDefinition FromSection(IniSection section, int activationElement)
    {
        var damage = section.GetFloats("damage", 2, 0);
        var pause = section.GetFloats("pausetime", 2, 0);
        var groundVelocity = section.GetFloats("ground.velocity", 2, 0);
        var airVelocity = section.GetFloats("air.velocity", 2, 0);

        return new HitDefinition
        {
            ActivationElement = activationElement,
            Damage = (int)damage[0],
            GuardDamage = (int)damage[1],
            GuardFlag = section.GetText("guardflag").ToUpperInvariant(),
            HitFlag = section.GetText("hitflag", "MAF").ToUpperInvariant(),
            AttackerPause = (int)pause[0],
            DefenderPause = (int)pause[1],
            GroundType = ParseHeight(section.GetText("ground.type", "High")),
            AnimType = ParseStrength(section.GetText("animtype", "Light")),
            GroundHitTime = Math.Max(1, section.GetInt("ground.hittime", 12)),
            GroundSlideTime = section.GetInt("ground.slidetime", 0),
            GroundVelocityX = groundVelocity[0],
            GroundVelocityY = groundVelocity[1],
            AirVelocityX = airVelocity[0],
            AirVelocityY = airVelocity[1],
            Fall = section.GetBool("fall", false)
        };
    }

    public bool CanBeGuarded(char stance) =>
        GuardFlag.Contains(stance) || (GuardFlag.Contains('M') && stance is 'H' or 'L');

    public bool CanHit(char stance) =>
        HitFlag.Contains(stance) || (HitFlag.Contains('M') && stance is 'H' or 'L');

    private static HitHeight ParseHeight(string text) => text.Trim().ToLowerInvariant() switch
    {
        "low" => HitHeight.Low,
        "trip" => HitHeight.Trip,
        _ => HitHeight.High
    };

    private static HitStrength ParseStrength(string text) => text.Trim().ToLowerInvariant() switch
    {
        "medium" or "med" => HitStrength.Medium,
        "hard" or "heavy" or "back" => HitStrength.Hard,
        "up" or "diagup" => HitStrength.Up,
        _ => HitStrength.Light
    };
}

public enum HitHeight { High, Low, Trip }

public enum HitStrength { Light, Medium, Hard, Up }
