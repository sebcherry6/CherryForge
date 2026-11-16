using System.Buffers.Binary;
using CherryForge.Core.Import;

namespace CherryForge.Core.Tests;

public class PngWriterTests
{
    [Fact]
    public void Writes_a_valid_png_header_and_end()
    {
        var rgba = new byte[2 * 3 * 4];
        rgba[0] = 255;
        rgba[3] = 255; // one red pixel, the rest see-through

        using var stream = new MemoryStream();
        PngWriter.Write(stream, 2, 3, rgba);
        var png = stream.ToArray();

        // signature, then IHDR with the size and RGBA colour type
        Assert.Equal(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }, png[..8]);
        Assert.Equal("IHDR", System.Text.Encoding.ASCII.GetString(png, 12, 4));
        Assert.Equal(2, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)));
        Assert.Equal(3, BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20)));
        Assert.Equal(6, png[25]);

        // every PNG ends with the same IEND chunk, CRC included
        Assert.Equal(new byte[] { 0, 0, 0, 0, 0x49, 0x45, 0x4E, 0x44, 0xAE, 0x42, 0x60, 0x82 }, png[^12..]);
    }

    [Fact]
    public void Refuses_pixel_data_of_the_wrong_size()
    {
        Assert.Throws<ArgumentException>(() => PngWriter.Write(new MemoryStream(), 2, 2, new byte[3]));
    }
}
