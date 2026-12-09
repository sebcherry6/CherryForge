using CherryForge.Core.Fight;
using CherryForge.Core.Rigs;

namespace CherryForge.Core.Tests;

// The extra movement live fighters get on top of their frames: in-betweens and breathing.
public class LiveMotionTests
{
    private static readonly RigPose A = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0);
    private static readonly RigPose B = new(10, 20, 30, 40, 50, 60, 70, 80, 90, 100, 8);

    [Theory]
    [InlineData("walk-forward-3", "walk-forward")]
    [InlineData("stand-1", "stand")]
    [InlineData("jab", "jab")]
    [InlineData("get-up-12", "get-up")]
    public void A_sprite_name_gives_its_animation(string sprite, string animation)
    {
        Assert.Equal(animation, LiveMotion.AnimationOf(sprite));
    }

    [Fact]
    public void Loose_moves_are_smoothed_and_attacks_keep_their_snap()
    {
        Assert.True(LiveMotion.Smooths("stand-2"));
        Assert.True(LiveMotion.Smooths("walk-back-4"));
        Assert.False(LiveMotion.Smooths("heavy-punch-2"));
        Assert.False(LiveMotion.Smooths("hit-high-1"));
    }

    [Fact]
    public void Lerp_goes_from_one_pose_to_the_next()
    {
        Assert.Equal(A, LiveMotion.Lerp(A, B, 0));
        Assert.Equal(B, LiveMotion.Lerp(A, B, 1));
        var half = LiveMotion.Lerp(A, B, 0.5);
        Assert.Equal(5, half.T, 6);
        Assert.Equal(50, half.Bk, 6);
        Assert.Equal(4, half.Dx, 6);
        Assert.Equal(B, LiveMotion.Lerp(A, B, 3)); // clamped
    }

    [Fact]
    public void Standing_fighters_breathe_and_attacking_ones_dont()
    {
        Assert.Equal(B, LiveMotion.Breathe(B, "heavy-punch-2", 37));
        var breaths = Enumerable.Range(0, 150).Select(t => LiveMotion.Breathe(B, "stand-1", t).T).ToList();
        Assert.True(breaths.Max() - breaths.Min() > 2, "the chest should rise and fall");
        Assert.True(breaths.Max() - breaths.Min() < 4, "but only a little");
        // two fighters a phase apart don't breathe in step
        Assert.NotEqual(LiveMotion.Breathe(B, "stand-1", 20, 0), LiveMotion.Breathe(B, "stand-1", 20, 53));
    }

    [Fact]
    public void Frame_progress_runs_from_zero_towards_one_and_the_next_frame_follows_on()
    {
        var match = TestFights.NewMatch(TestFights.Load("temper"), TestFights.Load("grind"));
        var fighter = match.P1;
        Assert.InRange(fighter.FrameProgress, 0f, 1f);

        // standing loops, so there's always a next frame, and it's the one the fighter moves on to
        for (int i = 0; i < 120; i++)
        {
            var next = fighter.NextFrame;
            Assert.NotNull(next);
            int index = fighter.FrameIndex;
            var progress = fighter.FrameProgress;
            match.Tick(FighterInput.None, FighterInput.None);
            if (fighter.FrameIndex != index)
                Assert.Same(next, fighter.CurrentFrame);
            else
                Assert.True(fighter.FrameProgress >= progress);
        }
    }
}
