using CherryForge.Core.Air;

namespace CherryForge.Core.Tests;

public class AirFileTests
{
    private static readonly AirFile Kfm = AirFile.Load(TestContent.PathTo("chars", "kfm", "kfm.air"));

    [Fact]
    public void Standing_animation_uses_the_default_hurt_boxes_on_every_frame()
    {
        var standing = Kfm.Find(0)!;

        Assert.Equal(11, standing.Frames.Count);
        Assert.All(standing.Frames, f => Assert.Equal(2, f.HurtBoxes.Count));
        Assert.Equal(new ClsnBox(-13, -79, 16, 0), standing.Frames[0].HurtBoxes[0]);
    }

    [Fact]
    public void Light_punch_only_has_an_attack_box_on_its_third_frame()
    {
        var jab = Kfm.Find(200)!;

        Assert.Equal(5, jab.Frames.Count);
        Assert.Empty(jab.Frames[1].AttackBoxes);
        Assert.Equal(new ClsnBox(16, -80, 61, -71), Assert.Single(jab.Frames[2].AttackBoxes));
        Assert.Empty(jab.Frames[3].AttackBoxes);
    }

    [Fact]
    public void Loopstart_is_remembered()
    {
        // the neutral jump loops its last two frames while in the air
        Assert.Equal(7, Kfm.Find(41)!.LoopStart);
    }

    [Fact]
    public void Flip_flags_are_read()
    {
        Assert.True(Kfm.Find(5)!.Frames[0].FlipHorizontal);
        Assert.False(Kfm.Find(5)!.Frames[1].FlipHorizontal);
    }

    [Fact]
    public void Frames_that_hold_forever_make_the_total_time_minus_one()
    {
        Assert.Equal(-1, Kfm.Find(130)!.TotalTime);
        Assert.Equal(12, Kfm.Find(200)!.TotalTime);
    }

    [Fact]
    public void Boxes_are_sorted_whatever_order_the_corners_are_written_in()
    {
        var air = AirFile.Parse("""
            [Begin Action 1]
            Clsn2: 1
             Clsn2[0] = 10, 0, -10, -50
            1,0, 0,0, 5
            """);

        Assert.Equal(new ClsnBox(-10, -50, 10, 0), air.Find(1)!.Frames[0].HurtBoxes[0]);
    }
}
