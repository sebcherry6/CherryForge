namespace CherryForge.Core.Cns;

// A step in a move: when a given animation frame starts, nudge the fighter (PosAdd) or set their
// speed (VelSet) - e.g. Breaker lunges forward on its second frame. fighter.json "steps".
// X is relative to the way the character is facing.
public sealed record AnimElemStep(int Element, AnimElemStepKind Kind, float? X, float? Y);

public enum AnimElemStepKind { PosAdd, VelSet }
