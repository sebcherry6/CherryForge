namespace CherryForge.Core.Fight;

public enum MatchPhase
{
    Intro,      // both fighters play their intro animation
    RoundCall,  // "ROUND 1"
    FightCall,  // "FIGHT!" - fighters can already move
    Fighting,
    RoundOver,  // KO or time over, win poses
    MatchOver,
    Meltdown    // after the winning KO: the winner has a few seconds to enter their Meltdown
}

public enum MatchEventKind
{
    Swing,
    Hit,
    HeavyHit,
    Guard,
    KnockOut,
    FloorImpact,
    RoundCall,
    Fight,
    Counter,      // a counter stance caught a hit
    SuperPause,       // a Forge Art or Heartfire froze the fight
    StrikeWhileHot,   // the Meltdown window opens
    MeltdownFinish,   // the Meltdown's killing blow lands
    WallBounce,       // someone got bounced off the edge of the screen
    Overheat,         // someone dropped low enough to overheat
    Grab,             // a throw caught someone
    ThrowEscape,      // ...and they broke out of it
    ProjectileFired,  // a projectile just left someone's hands
    ProjectileClash,  // two projectiles met and cancelled out
    Armour,           // an armoured move soaked up a hit and kept going
    CinematicStart,   // a Heartfire landed (or a Meltdown started) and its sequence begins
    CinematicImpact,  // one of a cinematic's big hits - impact frame, the works
    KiCharge          // someone started powering up
}

// Something the game should show or play a sound for. X/Y are stage coordinates where it happened.
public readonly record struct MatchEvent(MatchEventKind Kind, float X, float Y);
