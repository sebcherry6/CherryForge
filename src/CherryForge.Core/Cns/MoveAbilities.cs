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
