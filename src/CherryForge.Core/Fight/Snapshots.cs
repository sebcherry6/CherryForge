using CherryForge.Core.Air;
using CherryForge.Core.Cns;
using CherryForge.Core.Numerics;

namespace CherryForge.Core.Fight;

// Frozen copies of everything that changes during a fight.
// Rollback netcode saves one every tick, and when a late input arrives it restores an older one
// and replays forward. They're immutable, so keeping a few seconds of them around is safe.
//
// The things they point at (animations, states, HitDefs) come from the character files and never
// change, so sharing those references is fine.

public sealed record CommandSnapshot(
    (int Direction, long Tick)[] Directions,
    (InputButtons Button, long Tick)[] Presses,
    int LastDirection,
    InputButtons LastHeld,
    long Tick,
    InputButtons Pressed,
    long ConsumedTick);

public sealed record FighterSnapshot
{
    // hits taken in the combo they're in now (for damage scaling) - not required, so older code needn't set it
    public int ComboHits { get; init; }
    public int ComboMoves { get; init; }
    public int ComboSource { get; init; }
    public int MoveCount { get; init; }

    public required Fix X { get; init; }
    public required Fix Y { get; init; }
    public required Fix VelX { get; init; }
    public required Fix VelY { get; init; }
    public required int Facing { get; init; }
    public required int Life { get; init; }
    public required int Power { get; init; }
    public required FighterState State { get; init; }
    public required int StateTime { get; init; }
    public required bool ControlEnabled { get; init; }
    public required int HitPause { get; init; }
    public required bool IsKnockedOut { get; init; }
    public required bool StartedMoveThisTick { get; init; }
    public required bool Landed { get; init; }
    public required FighterInput Input { get; init; }

    public required AirAction? Animation { get; init; }
    public required int AnimNumber { get; init; }
    public required int FrameIndex { get; init; }
    public required bool AnimFinished { get; init; }
    public required int FrameTick { get; init; }
    public required bool LoopAnimation { get; init; }

    public required bool AirAttackUsed { get; init; }
    public required StateDefinition? ActiveState { get; init; }
    public required HitDefinition? ActiveHitDef { get; init; }
    public required bool HitDefConnected { get; init; }
    public required bool MoveContact { get; init; }
    public required int JuggleCount { get; init; }
    public required bool StunCrouching { get; init; }
    public required bool Bounced { get; init; }
    public required bool WallBounce { get; init; }
    public required bool Overheated { get; init; }
    public required int StunTime { get; init; }
    public required int SlideTime { get; init; }
    public required BuffDefinition? Buff { get; init; }
    public required int BuffTime { get; init; }
    public required int ArmourHits { get; init; }

    public required CommandSnapshot Commands { get; init; }
}

public sealed record MatchSnapshot
{
    public int CinematicOwner { get; init; }
    public int CinematicMove { get; init; }
    public int CinematicBeat { get; init; }
    public int CinematicTick { get; init; }
    public int CinematicFreeze { get; init; }
    public Fix AttackerTargetX { get; init; }
    public Fix VictimTargetX { get; init; }

    public required MatchPhase Phase { get; init; }
    public required int PhaseTime { get; init; }
    public required int RoundNumber { get; init; }
    public required int P1Wins { get; init; }
    public required int P2Wins { get; init; }
    public required int TimeLeft { get; init; }
    public required int TimerTicks { get; init; }
    public required bool PosesDone { get; init; }
    public required Fix CameraX { get; init; }
    public required Fix CameraY { get; init; }

    // 0 = nobody, 1 = P1, 2 = P2
    public required int RoundWinner { get; init; }
    public required int MatchWinner { get; init; }
    public required bool RoundWasDraw { get; init; }
    public required bool RoundEndedOnTime { get; init; }
    public required bool MeltdownPending { get; init; }
    public required int CalmTicks { get; init; }
    public required int ThrowOwner { get; init; }
    public required int ThrowTicks { get; init; }
    public required GrabDefinition? Grab { get; init; }
    public required IReadOnlyList<ProjectileSnapshot> Projectiles { get; init; }
    public required bool MeltdownStarted { get; init; }
    public required string? FinishEffect { get; init; }
    public required int FinishTime { get; init; }
    public required int SuperPause { get; init; }
    public required int SuperPauseOwner { get; init; }

    public required FighterSnapshot P1 { get; init; }
    public required FighterSnapshot P2 { get; init; }
}
