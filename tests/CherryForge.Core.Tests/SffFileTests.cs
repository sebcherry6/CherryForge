using CherryForge.Core.Sff;

namespace CherryForge.Core.Tests;

// These run against the Forge Core stage's sprites (content/stages/forge-core.sff, original
// WebCherry art). The expected numbers were taken from a separate decode of that file.
public class SffFileTests
{
    private static readonly SffFile ForgeCore = SffFile.Load(TestContent.PathTo("stages", "forge-core.sff"));

    [Fact]
    public void Reads_the_whole_sprite_and_palette_tables()
    {
        Assert.Equal(4, ForgeCore.Sprites.Count);
        Assert.Equal(4, ForgeCore.Palettes.Count);
    }

    [Fact]
    public void The_furnace_sprite_has_the_right_size_and_axis()
    {
        var furnace = ForgeCore.Find(1, 0);

        Assert.NotNull(furnace);
        Assert.Equal(170, furnace.Width);
        Assert.Equal(150, furnace.Height);
        Assert.Equal(85, furnace.AxisX);
        Assert.Equal(150, furnace.AxisY);
        Assert.Equal(SffCompression.Rle8, furnace.Format);
    }

    [Fact]
    public void Rle8_sprite_decodes_to_the_expected_pixels()
    {
        var furnace = ForgeCore.Find(1, 0)!;
        var pixels = ForgeCore.GetPixels(furnace);

        Assert.Equal(170 * 150, pixels.Length);
        Assert.Equal(2143730, pixels.Sum(p => (int)p));
        Assert.Equal(237, pixels[75 * 170 + 85]);
        Assert.Equal(256, ForgeCore.GetPalette(furnace).Colours.Count);
    }

    [Fact]
    public void Every_sprite_decodes_to_its_full_size()
    {
        foreach (var sprite in ForgeCore.Sprites)
            Assert.Equal(sprite.Width * sprite.Height, ForgeCore.GetPixels(sprite).Length);
    }

    [Fact]
    public void Rejects_files_that_are_not_sff()
    {
        Assert.Throws<InvalidDataException>(() => SffFile.Parse(new byte[600]));
    }
}
