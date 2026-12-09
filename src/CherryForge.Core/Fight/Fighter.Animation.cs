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

    // For drawing only - nothing in the fight reads these, so they can't affect timing or rollback.
    // How far through the current frame it is (0 = just started, nearly 1 = about to change),
    // and the frame that comes next (null when the animation stops on this one).
    public float FrameProgress => CurrentFrame is { Time: > 0 } frame ? Math.Clamp(_frameTick / (float)frame.Time, 0f, 1f) : 0f;

    public AirFrame? NextFrame
    {
        get
        {
            if (Animation == null || CurrentFrame is not { Time: > 0 })
                return null;
            int next = FrameIndex + 1;
            if (next >= Animation.Frames.Count)
            {
                if (!_loopAnimation)
                    return null;
                next = Animation.LoopStart;
            }
            return Animation.Frames[next];
        }
    }

    private bool HasAnim(int number) => Character.FindAnimation(number) != null;

    // loop = false holds the last frame when it ends instead of starting again,
    // which is what attacks, hit reactions and transitions want
    private void ChangeAnim(int number, bool loop = true)
    {
        Animation = Character.FindAnimation(number) ?? Character.FindAnimation(0);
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
