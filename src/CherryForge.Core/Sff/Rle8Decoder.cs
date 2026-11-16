namespace CherryForge.Core.Sff;

// RLE8 is simple: a byte with the top two bits set to 01 is a run (low 6 bits = length)
// followed by the colour to repeat. Anything else is a single pixel of that colour.
internal static class Rle8Decoder
{
    public static byte[] Decode(ReadOnlySpan<byte> source, int pixelCount)
    {
        var pixels = new byte[pixelCount];
        int read = 0;
        int written = 0;

        while (written < pixelCount && read < source.Length)
        {
            byte value = source[read++];

            if ((value & 0xC0) == 0x40)
            {
                int runLength = value & 0x3F;
                byte colour = source[read++];

                for (int i = 0; i < runLength && written < pixelCount; i++)
                    pixels[written++] = colour;
            }
            else
            {
                pixels[written++] = value;
            }
        }

        return pixels;
    }
}
