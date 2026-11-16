using CherryForge.Core.Sff;

namespace CherryForge.Core.Tests;

// These run against Kung Fu Man's sprites in content/chars/kfm.
// The expected numbers were taken from a known-good decode of that file.
public class SffFileTests
{
    private static readonly SffFile Kfm = SffFile.Load(TestContent.PathTo("chars", "kfm", "kfm.sff"));

    [Fact]
    public void Reads_the_whole_sprite_and_palette_tables()
    {
        Assert.Equal(281, Kfm.Sprites.Count);
        Assert.Equal(7, Kfm.Palettes.Count);
    }

    [Fact]
    public void Standing_sprite_has_the_right_size_and_axis()
    {
        var standing = Kfm.Find(0, 0);

        Assert.NotNull(standing);
        Assert.Equal(47, standing.Width);
        Assert.Equal(106, standing.Height);
        Assert.Equal(18, standing.AxisX);
        Assert.Equal(105, standing.AxisY);
        Assert.Equal(SffCompression.Lz5, standing.Format);
    }

    [Fact]
    public void Lz5_sprite_decodes_to_the_expected_pixels()
    {
        var pixels = Kfm.GetPixels(Kfm.Find(0, 0)!);

        Assert.Equal(47 * 106, pixels.Length);
        Assert.Equal(2604, pixels.Count(p => p != 0));
        Assert.Equal(0, pixels[0]); // top-left corner is empty space
        Assert.Equal(32, Kfm.GetPalette(Kfm.Find(0, 0)!).Colours.Count);
    }

    [Fact]
    public void Rle8_portrait_decodes_with_its_256_colour_palette()
    {
        var portrait = Kfm.Find(9000, 1)!;
        var pixels = Kfm.GetPixels(portrait);

        Assert.Equal(SffCompression.Rle8, portrait.Format);
        Assert.Equal(120 * 140, pixels.Length);
        Assert.Equal(11069, pixels.Count(p => p != 0));
        Assert.Equal(256, Kfm.GetPalette(portrait).Colours.Count);
    }

    [Fact]
    public void Linked_sprite_reuses_the_image_it_points_to()
    {
        // 5001,0 has no data of its own and links to sprite #86 in the table
        var linked = Kfm.Find(5001, 0)!;

        Assert.Equal(Kfm.GetPixels(Kfm.Sprites[86]), Kfm.GetPixels(linked));
    }

    [Fact]
    public void Rejects_files_that_are_not_sff()
    {
        Assert.Throws<InvalidDataException>(() => SffFile.Parse(new byte[600]));
    }
}
