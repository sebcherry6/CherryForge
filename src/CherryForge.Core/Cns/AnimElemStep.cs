namespace CherryForge.Core.Cns;

// A PosAdd or VelSet controller that fires when a given animation element starts,
// e.g. KFM's palm strike steps forward 20 pixels on element 2.
// X is relative to the way the character is facing.
public sealed record AnimElemStep(int Element, AnimElemStepKind Kind, float? X, float? Y);

public enum AnimElemStepKind { PosAdd, VelSet }
