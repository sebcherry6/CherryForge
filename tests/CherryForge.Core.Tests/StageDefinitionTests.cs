using CherryForge.Core.Sff;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

public class StageDefinitionTests
{
    [Fact]
    public void Reads_the_mountainside_temple()
    {
        var stage = StageDefinition.Load(TestContent.PathTo("stages", "kfm.def"));

        Assert.Equal("Mountainside Temple", stage.DisplayName);
        Assert.Equal(200, stage.ZOffset);
        Assert.Equal(-70, stage.P1StartX);
        Assert.Equal(150, stage.CameraBoundRight);
        Assert.Equal(7, stage.Elements.Count);
        Assert.True(File.Exists(stage.SpriteFile));
    }

    [Fact]
    public void Parallax_floor_and_see_through_reflection_are_understood()
    {
        var stage = StageDefinition.Load(TestContent.PathTo("stages", "kfm.def"));

        var floor = stage.Elements.Single(e => e.Name == "BG Floor");
        Assert.Equal(BackgroundType.Parallax, floor.Type);
        Assert.Equal(1.75f, floor.XScaleBottom);

        // addalpha 128,128 is a 50/50 blend
        var reflection = stage.Elements.Single(e => e.Name == "BG Wall reflection on floor");
        Assert.Equal(BackgroundBlend.None, reflection.Blend);
        Assert.Equal(0.5f, reflection.Opacity);
    }

    [Theory]
    [InlineData("cherry-rooftop.def", "Cherry Rooftop")]
    [InlineData("forge-core.def", "Forge Core")]
    [InlineData("stage0.def", "Training Room")]
    public void Every_bundled_stage_loads_and_all_its_sprites_decode(string file, string name)
    {
        var stage = StageDefinition.Load(TestContent.PathTo("stages", file));
        var sprites = SffFile.Load(stage.SpriteFile);

        Assert.Equal(name, stage.DisplayName);
        foreach (var element in stage.Elements)
        {
            var sprite = sprites.Find(element.SpriteGroup, element.SpriteNumber);
            Assert.NotNull(sprite);
            Assert.Equal(sprite.Width * sprite.Height, sprites.GetPixels(sprite).Length);
        }
    }
}
