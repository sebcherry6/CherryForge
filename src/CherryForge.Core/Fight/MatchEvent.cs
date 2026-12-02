namespace CherryForge.Core.Fight;

public enum MatchPhase
{
    Intro,      // both fighters play their intro animation
    RoundCall,  // "ROUND 1"
    FightCall,  // "FIGHT!" - fighters can already move
    Fighting,
    RoundOver,  // KO or time over, win poses
    MatchOver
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
    SuperPause    // a Forge Art or Heartfire froze the fight
}

// Something the game should show or play a sound for. X/Y are stage coordinates where it happened.
public readonly record struct MatchEvent(MatchEventKind Kind, float X, float Y);
