namespace CherryForge.Core.Cns;

// A timed boost a move gives the fighter who uses it (Temper's Overdrive).
// Percentages so the maths stays in whole numbers: 100 = normal, 120 = 20% more.
//   Speed   - walking, running and jumping across
//   Damage  - damage dealt
//   Defence - damage taken is divided by it, so 125 takes a fifth less
public sealed record BuffDefinition(int Ticks, int SpeedPercent = 100, int DamagePercent = 100, int DefencePercent = 100);

// A counter stance (Temper's Redline): get hit while the move is on frames FirstFrame..LastFrame
// and instead of taking the hit, the fighter goes straight into Move, the counter strike.
public sealed record CounterDefinition(int FirstFrame, int LastFrame, int Move);

// The killing blow of a Meltdown. When the move reaches Frame the loser gets Effect
// ("shatter", "melt" or "burn" - how they're destroyed, drawn by the game). Range is how far in front
// of the loser the winner is placed when the Meltdown starts, in the fighter's own pixels.
public sealed record FinishDefinition(int Frame, string Effect, int Range);

// A throw. When the move reaches Frame, anyone grabbable within Range (fighter's own pixels, measured
// centre to centre) is caught. They get a moment to escape; if they don't, they take Damage and are
// thrown with Velocity (their point of view, like a hit: negative x = away). Behind = thrown over the
// thrower's shoulder to land on the other side.
// Something the move fires. It appears when the move reaches Frame, at Offset from the fighter
// (their own pixels, x forward), flies at Velocity per tick (forward is +x) for up to Life ticks, and
// plays Animation (its boxes do the hitting). Hit is one hit, like an entry in "hits".
public sealed record ProjectileDefinition(int Frame, int Animation, float OffsetX, float OffsetY,
    float VelocityX, float VelocityY, int Life, HitDefinition Hit)
{
    // Ki attacks (blasts and beams) are pure energy: no animation, the game draws them as a glow.
    // Box is their hit box (the fighter's pixels around where it is, x forward) when there's no
    // animation to take boxes from.
    public EnergyLook? Energy { get; init; }
    public float[]? Box { get; init; }

    // a beam keeps hitting: Hits hits in all, one every Every ticks while it's touching them. The last
    // one knocks them down. When two meet, each loses a hit - so a beam pushes straight through a blast.
    public int Hits { get; init; } = 1;
    public int Every { get; init; } = 6;
}

// How a ki attack looks. Kind is "orb" (a ball of energy) or "beam" (a beam back to whoever fired it).
// Size is its radius, in the fighter's pixels.
public sealed record EnergyLook(byte R, byte G, byte B, float Size, string Kind)
{
    public bool IsBeam => Kind == "beam";

    // where the ki gathers between the hands before it's thrown (fighter's pixels from the feet), for the
    // glow that builds up there. Null = nowhere in particular.
    public float[]? Gather { get; init; }
}

// A Heartfire or Meltdown that turns into a scripted sequence when it lands: the fight stops, the camera
// closes in, and the two fighters play out the beats one after the other. See docs/fighter-format.md.
public sealed record CinematicDefinition(IReadOnlyList<CinematicBeat> Beats)
{
    // how the victim's sent flying at the end, in the attacker's pixels (negative x = away)
    public float LaunchX { get; init; } = -10;
    public float LaunchY { get; init; } = -12;
    public int TotalTicks => Beats.Sum(b => b.Ticks);
}

// One beat of a cinematic.
//   Attacker / Victim - animation numbers to play (-1 = carry on with what they're doing)
//   Gap               - how far apart they end up, in the attacker's pixels (0 = leave it)
//   Lift / AttackerLift - how high off the floor each ends up (pixels, up is positive)
//   Glide             - ticks to get to those positions (the rest of the beat they hold still)
//   Damage            - taken by the victim as the beat starts (it can't KO until the last beat)
//   Fx                - what the game does on screen: flash, shake, impact, zoom, blackout, energy,
//                       blood, xray, slam, speedlines. Purely for show.
//   Zoom              - how close the camera gets (1 = normal)
public sealed record CinematicBeat(int Ticks, int Attacker, int Victim, float Gap, float Lift, float AttackerLift,
    int Glide, int Damage, IReadOnlyList<string> Fx, float Zoom)
{
    public bool Has(string fx) => Fx.Contains(fx);
}

// Escapable = false for a command grab: no breaking out with light punch + light kick.
public sealed record GrabDefinition(int Frame, int Range, int Damage, float VelocityX, float VelocityY, bool Behind,
    bool Escapable = true);

// Armour (Kiln's moves): while the move is on frames FirstFrame..LastFrame it soaks up to Hits hits.
// They still do their damage, but the move carries on instead of being knocked out of.
// A hit that would KO them goes through as normal.
public sealed record ArmourDefinition(int FirstFrame, int LastFrame, int Hits);
