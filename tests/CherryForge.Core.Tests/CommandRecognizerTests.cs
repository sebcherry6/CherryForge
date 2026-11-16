using CherryForge.Core.Cmd;
using CherryForge.Core.Fight;

namespace CherryForge.Core.Tests;

public class CommandRecognizerTests
{
    private static readonly CommandDefinition QuarterCircleX = CommandDefinition.Parse("QCF_x", "~D, DF, F, x", 15);
    private static readonly CommandDefinition DashForward = CommandDefinition.Parse("FF", "F, F", 10);

    private const InputButtons Down = InputButtons.Down;
    private const InputButtons Right = InputButtons.Right;
    private const InputButtons Left = InputButtons.Left;

    [Fact]
    public void Quarter_circle_forward_then_x_matches()
    {
        var recognizer = Feed(facing: 1, Down, Down | Right, Right, Right | InputButtons.X);

        Assert.True(recognizer.Matches(QuarterCircleX));
    }

    [Fact]
    public void Forward_means_left_when_facing_left()
    {
        var recognizer = Feed(facing: -1, Down, Down | Left, Left, Left | InputButtons.X);

        Assert.True(recognizer.Matches(QuarterCircleX));
    }

    [Fact]
    public void Pressing_x_without_the_motion_does_not_match()
    {
        var recognizer = Feed(facing: 1, Right, Right, Right | InputButtons.X);

        Assert.False(recognizer.Matches(QuarterCircleX));
    }

    [Fact]
    public void Motion_that_took_too_long_does_not_match()
    {
        var inputs = new List<InputButtons> { Down, Down | Right };
        inputs.AddRange(Enumerable.Repeat(Right, 20));
        inputs.Add(Right | InputButtons.X);

        var recognizer = Feed(1, inputs.ToArray());

        Assert.False(recognizer.Matches(QuarterCircleX));
    }

    [Fact]
    public void Double_tap_needs_a_release_in_between()
    {
        var tapped = Feed(facing: 1, Right, InputButtons.None, Right);
        var held = Feed(facing: 1, Right, Right, Right);

        Assert.True(tapped.Matches(DashForward));
        Assert.False(held.Matches(DashForward));
    }

    [Fact]
    public void Commands_with_hold_symbols_are_marked_unsupported()
    {
        Assert.False(CommandDefinition.Parse("blocking", "$F, x", 3).IsSupported);
        Assert.True(QuarterCircleX.IsSupported);
        Assert.True(QuarterCircleX.HasMotion);
    }

    private static CommandRecognizer Feed(int facing, params InputButtons[] ticks)
    {
        var recognizer = new CommandRecognizer();
        foreach (var held in ticks)
            recognizer.Record(new FighterInput(held), facing);
        return recognizer;
    }
}
