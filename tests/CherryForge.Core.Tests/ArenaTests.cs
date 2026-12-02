using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Numerics;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// CherryForge's own arena format, with The Forge Floor (arena 01) as the real example.
public class ArenaTests
{
    private static readonly ArenaDefinition ForgeFloor = ArenaDefinition.Load(TestContent.PathTo("arenas", "forge-floor", "arena.json"));

    [Fact]
    public void Drawing_pixels_turn_into_stage_units()
    {
        var stage = ForgeFloor.Stage;

        // drawn at 1704x960, four times the 426x240 screen
        Assert.Equal(0.25f, ForgeFloor.Scale, 4);
        Assert.Equal(ArenaDefinition.ScreenWidth, stage.LocalWidth);
        Assert.Equal(220f, stage.ZOffset, 3);
        Assert.Equal(-70f, stage.P1StartX, 3);
        Assert.Equal(70f, stage.P2StartX, 3);
        Assert.Equal(-390f, stage.LeftBound, 3);
        Assert.Equal(200f, stage.CameraBoundRight, 3);
    }

    [Fact]
    public void Every_layer_image_is_there()
    {
        Assert.NotEmpty(ForgeFloor.Layers);
        foreach (var layer in ForgeFloor.Layers)
            Assert.True(File.Exists(layer.Image), $"{layer.Image} is missing");

        Assert.Contains(ForgeFloor.Layers, l => l.Front);
        Assert.Contains(ForgeFloor.Layers, l => l.Additive && l.PulseSpeed > 0);
        Assert.NotEmpty(ForgeFloor.Embers);
    }

    [Fact]
    public void A_fight_on_it_stays_inside_the_arena_and_the_screen()
    {
        var temper = Character.Load(TestContent.PathTo("fighters", "temper", "fighter.json"));
        var kfm = Character.Load(TestContent.PathTo("chars", "kfm", "kfm.def"));
        var stage = ForgeFloor.Stage;
        var match = new Match(stage, new Fighter(temper, 1, 1), new Fighter(kfm, 2, 1));
        var cpu1 = new CpuController(21);
        var cpu2 = new CpuController(22);

        for (int tick = 0; tick < 3000 && match.Phase != MatchPhase.MatchOver; tick++)
        {
            match.Tick(cpu1.NextInput(match.P1, match.P2), cpu2.NextInput(match.P2, match.P1));

            foreach (var fighter in new[] { match.P1, match.P2 })
            {
                Assert.InRange(fighter.X.ToFloat(), stage.LeftBound, stage.RightBound);
                Assert.True(Fix.Abs(fighter.X - match.CameraX).ToFloat() <= stage.LocalWidth / 2f, $"off screen on tick {tick}");
            }
        }
    }
}
