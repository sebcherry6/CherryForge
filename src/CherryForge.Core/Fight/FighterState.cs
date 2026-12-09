namespace CherryForge.Core.Fight;

// What a fighter is doing right now. These stand in for MUGEN's common states (0, 10, 20, 40, 5000...)
// until CherryForge runs common1.cns itself.
public enum FighterState
{
    Intro,
    Stand,
    Walk,
    Crouch,
    JumpStart,
    Air,
    Land,
    Run,
    Guard,
    Attack,
    GuardHit,
    HitStun,
    Fall,
    Down,
    GetUp,
    Win,
    Lose,
    Dazed,  // beaten, swaying on their feet, waiting for the Meltdown
    Thrown, // caught in a throw, held until they escape or get thrown
    Charge, // powering up their ki (Forge + down)
    Cinematic // being moved by the Match through a Heartfire or Meltdown sequence
}

public enum HitOutcome { Missed, Hit, Guarded, Countered, Armoured }
