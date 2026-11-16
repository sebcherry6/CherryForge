namespace CherryForge.Core.Sff;

// LZ5 is what MUGEN 1.0 uses for nearly every character sprite.
//
// The stream starts with a control byte. Each of its 8 bits (lowest first) says what the
// next packet is: 0 = RLE packet (repeat a colour), 1 = LZ packet (copy earlier pixels).
// After 8 packets another control byte follows.
//
// The fiddly part is short LZ packets: their top 2 bits get "recycled". Every short packet
// donates 2 bits, and once 4 packets have donated 8 bits, those bits become the offset for
// that 4th packet instead of it reading an extra byte.
internal static class Lz5Decoder
{
    public static byte[] Decode(ReadOnlySpan<byte> source, int pixelCount)
    {
        var pixels = new byte[pixelCount];
        int read = 0;
        int written = 0;

        byte control = source[read++];
        int controlBit = 0;

        int recycled = 0;
        int recycledBits = 0;

        while (written < pixelCount)
        {
            int packet = source[read++];
            bool isLzPacket = (control & (1 << controlBit)) != 0;

            if (isLzPacket)
            {
                int offset;
                int copyLength;

                if ((packet & 0x3F) == 0)
                {
                    // long LZ packet: 10-bit offset, length in its own byte
                    offset = ((packet << 2) | source[read++]) + 1;
                    copyLength = source[read++] + 3;
                }
                else
                {
                    // short LZ packet: length in the low 6 bits, top 2 bits go in the recycle bin
                    recycled |= (packet & 0xC0) >> recycledBits;
                    recycledBits += 2;
                    copyLength = (packet & 0x3F) + 1;

                    if (recycledBits < 8)
                    {
                        offset = source[read++] + 1;
                    }
                    else
                    {
                        offset = recycled + 1;
                        recycled = 0;
                        recycledBits = 0;
                    }
                }

                // copy byte by byte on purpose - the source and destination can overlap
                for (int i = 0; i < copyLength && written < pixelCount; i++)
                {
                    pixels[written] = pixels[written - offset];
                    written++;
                }
            }
            else
            {
                int colour;
                int runLength;

                if ((packet & 0xE0) == 0)
                {
                    // long run: the packet is the colour, length comes from the next byte
                    colour = packet;
                    runLength = source[read++] + 8;
                }
                else
                {
                    // short run: top 3 bits are the length, low 5 bits the colour
                    colour = packet & 0x1F;
                    runLength = packet >> 5;
                }

                for (int i = 0; i < runLength && written < pixelCount; i++)
                    pixels[written++] = (byte)colour;
            }

            controlBit++;
            if (controlBit == 8 && written < pixelCount)
            {
                control = source[read++];
                controlBit = 0;
            }
        }

        return pixels;
    }
}
