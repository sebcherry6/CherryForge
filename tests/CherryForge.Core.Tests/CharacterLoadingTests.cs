using CherryForge.Core.Characters;
using CherryForge.Core.Cns;

namespace CherryForge.Core.Tests;

// Loads Kung Fu Man the same way the game does and checks the CNS/CMD bits came through.
public class CharacterLoadingTests
{
    private static readonly Character Kfm = Character.Load(TestContent.PathTo("chars", "kfm", "kfm.def"));

    [Fact]
    public void Reads_the_def_file()
    {
        Assert.Equal("Kung Fu Man", Kfm.DisplayName);
        Assert.Equal(320, Kfm.Definition.LocalWidth);
    }

    [Fact]
    public void Reads_constants_from_the_cns()
    {
        Assert.Equal(1000, Kfm.Constants.Life);
        Assert.Equal(2.4f, Kfm.Constants.WalkForward);
        Assert.Equal(-8.4f, Kfm.Constants.JumpY);
        Assert.Equal(0.44f, Kfm.Constants.Gravity);
    }

    [Fact]
    public void Light_punch_state_has_its_hitdef()
    {
        var jab = Kfm.States[200];
        var hit = Assert.Single(jab.HitDefs);

        Assert.Equal(200, jab.Anim);
        Assert.Equal('S', jab.Type);
        Assert.Equal(3, hit.ActivationElement);
        Assert.Equal(23, hit.Damage);
        Assert.Equal(11, hit.GroundHitTime);
        Assert.Equal(-4f, hit.GroundVelocityX);
        Assert.True(hit.CanBeGuarded('H'));
        Assert.True(hit.CanBeGuarded('L'));
    }

    [Fact]
    public void Crouching_jab_must_be_blocked_low()
    {
        var hit = Kfm.States[400].HitDefs[0];

        Assert.True(hit.CanBeGuarded('L'));
        Assert.False(hit.CanBeGuarded('H'));
    }

    [Fact]
    public void Kung_fu_palm_steps_forward_on_its_animation_elements()
    {
        var palm = Kfm.States[1000];

        Assert.Contains(palm.Steps, s => s.Element == 2 && s.Kind == AnimElemStepKind.PosAdd && s.X == 20);
        Assert.True(palm.HitDefs[0].Fall);
    }

    [Fact]
    public void Special_moves_come_from_the_cmd_file()
    {
        var palm = Assert.Single(Kfm.SpecialMoves, m => m.StateNumber == 1000);

        Assert.Equal("QCF_x", palm.CommandName);
        Assert.Equal(0, palm.RequiredPower);
        Assert.Contains(Kfm.SpecialMoves, m => m.StateNumber == 3000 && m.RequiredPower == 1000);
    }

    [Fact]
    public void Commands_using_hold_symbols_are_left_out_for_now()
    {
        // 1300 is triggered by "$F, x", which isn't supported yet
        Assert.DoesNotContain(Kfm.SpecialMoves, m => m.StateNumber == 1300);
    }
}
