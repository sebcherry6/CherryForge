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
    float VelocityX, float VelocityY, int Life, HitDefinition Hit);

// Escapable = false for a command grab: no breaking out with light punch + light kick.
public sealed record GrabDefinition(int Frame, int Range, int Damage, float VelocityX, float VelocityY, bool Behind,
    bool Escapable = true);

// Armour (Kiln's moves): while the move is on frames FirstFrame..LastFrame it soaks up to Hits hits.
// They still do their damage, but the move carries on instead of being knocked out of.
// A hit that would KO them goes through as normal.
public sealed record ArmourDefinition(int FirstFrame, int LastFrame, int Hits);
