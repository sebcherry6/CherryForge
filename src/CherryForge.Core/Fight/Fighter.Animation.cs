using CherryForge.Core.Air;

namespace CherryForge.Core.Fight;

// AIR playback for a fighter.
public sealed partial class Fighter
{
    private int _frameTick;
    private bool _loopAnimation = true;

    public AirAction? Animation { get; private set; }
    public int AnimNumber { get; private set; } = -1;

    // 0-based index into Animation.Frames. MUGEN's "AnimElem" is this + 1.
    public int FrameIndex { get; private set; }

    // true once the animation has played through (or reached a frame that holds forever)
    public bool AnimFinished { get; private set; }

    public AirFrame? CurrentFrame => Animation?.Frames[FrameIndex];

    private bool HasAnim(int number) => Character.Animations.Find(number) != null;

    // loop = false holds the last frame when it ends instead of starting again,
    // which is what attacks, hit reactions and transitions want
    private void ChangeAnim(int number, bool loop = true)
    {
        Animation = Character.Animations.Find(number) ?? Character.Animations.Find(0);
        AnimNumber = number;
        FrameIndex = 0;
        _frameTick = 0;
        _loopAnimation = loop;
        AnimFinished = false;
    }

    private void AdvanceAnimation()
    {
        if (Animation == null)
            return;

        var frame = Animation.Frames[FrameIndex];
        if (frame.Time < 0)
        {
            AnimFinished = true;
            return;
        }

        _frameTick++;
        if (_frameTick < Math.Max(1, frame.Time))
            return;

        _frameTick = 0;
        FrameIndex++;

        if (FrameIndex >= Animation.Frames.Count)
        {
            AnimFinished = true;
            FrameIndex = _loopAnimation ? Animation.LoopStart : Animation.Frames.Count - 1;
            return;
        }

        OnElementStarted(FrameIndex + 1);
    }
}
