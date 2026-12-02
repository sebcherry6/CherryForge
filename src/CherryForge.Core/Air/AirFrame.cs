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
    IReadOnlyList<ClsnBox> HurtBoxes)
{
    // a toned-down sprite (group 0, this number) shown instead when gore is switched off, -1 = none.
    // It only changes what's drawn: the frame's timing and boxes stay the same, so two players with
    // different gore settings still play exactly the same fight online.
    public int CleanSprite { get; init; } = -1;
}
