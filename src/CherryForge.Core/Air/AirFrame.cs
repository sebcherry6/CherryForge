namespace CherryForge.Core.Air;

// One element (frame) of an animation: which sprite to show, its offset, how long to show it,
// and the collision boxes that are active while it's showing.
// Time of -1 means "stay on this frame forever".
public sealed record AirFrame(
    int Group,
    int Number,
    int OffsetX,
    int OffsetY,
    int Time,
    bool FlipHorizontal,
    bool FlipVertical,
    IReadOnlyList<ClsnBox> AttackBoxes,
    IReadOnlyList<ClsnBox> HurtBoxes);
