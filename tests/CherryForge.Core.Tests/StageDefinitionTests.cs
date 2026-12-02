using CherryForge.Core.Sff;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Tests;

// The older .def + .sff stage format the two original test stages use.
public class StageDefinitionTests
{
    [Fact]
    public void Reads_the_forge_core()
    {
        var stage = StageDefinition.Load(TestContent.PathTo("stages", "forge-core.def"));

        Assert.Equal("Forge Core", stage.DisplayName);
        Assert.Equal(200, stage.ZOffset);
        Assert.Equal(-70, stage.P1StartX);
        Assert.Equal(150, stage.CameraBoundRight);
        Assert.True(File.Exists(stage.SpriteFile));
    }

    [Fact]
    public void A_parallax_floor_is_understood()
    {
        var stage = StageDefinition.Load(TestContent.PathTo("stages", "forge-core.def"));

        var floor = stage.Elements.Single(e => e.Name == "BG Floor");
        Assert.Equal(BackgroundType.Parallax, floor.Type);
        Assert.Equal(1.5f, floor.XScaleBottom);
    }

    [Fact]
    public void A_see_through_layer_is_understood()
    {
        // addalpha 128,128 is a 50/50 blend
        var folder = Path.Combine(Path.GetTempPath(), "cherryforge-stage-" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(folder);
        var def = Path.Combine(folder, "glass.def");
        File.WriteAllText(def, """
            [Info]
            displayname = "Glass"

            [BGdef]
            spr = glass.sff

            [BG Glass]
            type = normal
            spriteno = 0, 0
            trans = addalpha
            alpha = 128, 128
            """);

        var glass = StageDefinition.Load(def).Elements.Single(e => e.Name == "BG Glass");
        Assert.Equal(BackgroundBlend.None, glass.Blend);
        Assert.Equal(0.5f, glass.Opacity);
    }

    [Theory]
    [InlineData("cherry-rooftop.def", "Cherry Rooftop")]
    [InlineData("forge-core.def", "Forge Core")]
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
