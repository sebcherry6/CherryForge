using System.Runtime.InteropServices;

namespace CherryForge.Native;

// What Unreal reads back each frame. Plain structs laid out exactly as include/cherryforge.h says - if
// one of these changes, the header has to change with it (and CF_API_VERSION goes up).
//
// Positions are in stage units: the classic 320-wide fight space, x = 0 the middle of the arena, y = 0 the
// floor and going up is negative (MUGEN's way). Unreal turns that into centimetres.

[StructLayout(LayoutKind.Sequential)]
public struct CfFighterView
{
    public float X, Y;
    public float VelX, VelY;          // VelX is relative to facing (positive = forwards)
    public int Facing;                // 1 = facing right, -1 = left
    public int State;                 // CfState
    public int StateTime;             // ticks in that state
    public int Move;                  // the move being done (its state number), -1 for none
    public int Anim;                  // animation number, -1 for none
    public int AnimFrame;             // frame within it (0-based)
    public int AnimTime;              // ticks since the animation started - where to sample the matching Unreal animation
    public int AnimLength;            // its total length in ticks, -1 if it holds on a frame forever
    public int Life, MaxLife;
    public int Ki, MaxKi;
    public int Power, MaxPower;
    public int HitPause;              // frozen for this many ticks (hit stop)
    public int Flags;                 // CfFighterFlags
    public float Scale;               // how a big fighter's pixels map to stage units (1 for classic fighters)
}

[Flags]
public enum CfFighterFlags
{
    Airborne = 1,
    KnockedOut = 2,
    Control = 4,
    SimpleInputs = 8,
    Charging = 16,
    StartedMove = 32
}

[StructLayout(LayoutKind.Sequential)]
public struct CfMatchView
{
    public int Frame;                 // ticks since the match began
    public int Phase;                 // CfPhase
    public int PhaseTime;
    public int Round;
    public int P1Wins, P2Wins;
    public int TimeLeft;              // round clock, seconds
    public float CameraX, CameraY;    // where the fight's camera is centred, stage units
    public int SuperPauseTime;        // the fight's frozen for a super while above 0
    public int SuperPauseOwner;       // 1 or 2, 0 for none
    public int MatchWinner;           // 1 or 2 once it's over, 0 before then
    public int MeltdownTimeLeft;      // the window to start a Meltdown, 0 when there isn't one
    public int ProjectileCount;       // how many cf_projectiles will return
}

[StructLayout(LayoutKind.Sequential)]
public struct CfProjectileView
{
    public int Owner;                 // 1 or 2
    public float X, Y;
    public float StartX, StartY;      // where it was fired from - a beam stretches back to here
    public int Facing;
    public int Beam;                  // 1 for a beam, 0 for a blast
    public int Anim, AnimFrame;
    public int Age, TimeLeft;
}

[StructLayout(LayoutKind.Sequential)]
public struct CfEvent
{
    public int Kind;                  // CfEventKind
    public float X, Y;                // where it happened, stage units
}
