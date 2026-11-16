using System.Buffers.Binary;
using System.Text;

namespace CherryForge.Core.Sff;

// Reads MUGEN 1.0+ sprite files (SFF v2).
// v1 files (old WinMUGEN characters) are a different layout and aren't handled yet.
//
// Layout: a 512 byte header, then a table of sprite nodes and a table of palette nodes.
// The actual image and palette bytes live in two data blocks, "ldata" and "tdata".
public sealed class SffFile
{
    private const int HeaderSize = 512;
    private const int SpriteNodeSize = 28;
    private const int PaletteNodeSize = 16;
    private static readonly byte[] Signature = Encoding.ASCII.GetBytes("ElecbyteSpr\0");

    private readonly byte[] _data;
    private readonly Dictionary<(int Group, int Number), SffSprite> _spritesById = new();

    public IReadOnlyList<SffSprite> Sprites { get; }
    public IReadOnlyList<SffPalette> Palettes { get; }

    private SffFile(byte[] data, List<SffSprite> sprites, List<SffPalette> palettes)
    {
        _data = data;
        Sprites = sprites;
        Palettes = palettes;

        // some characters have duplicate ids - MUGEN uses the first one, so we do too
        foreach (var sprite in sprites)
            _spritesById.TryAdd((sprite.Group, sprite.Number), sprite);
    }

    public static SffFile Load(string path) => Parse(File.ReadAllBytes(path));

    public static SffFile Parse(byte[] data)
    {
        if (data.Length < HeaderSize || !data.AsSpan(0, Signature.Length).SequenceEqual(Signature))
            throw new InvalidDataException("Not an SFF file - the signature doesn't match.");

        // the version is stored back to front (lo3, lo2, lo1, hi), so v2.00 is 00 00 00 02
        int majorVersion = data[15];
        if (majorVersion != 2)
            throw new NotSupportedException($"SFF v{majorVersion} isn't supported yet, only v2 (MUGEN 1.0 and later).");

        var header = data.AsSpan(0, HeaderSize);
        int spriteTableOffset = ReadInt(header, 36);
        int spriteCount = ReadInt(header, 40);
        int paletteTableOffset = ReadInt(header, 44);
        int paletteCount = ReadInt(header, 48);
        int ldataOffset = ReadInt(header, 52);
        int tdataOffset = ReadInt(header, 60);

        var palettes = ReadPalettes(data, paletteTableOffset, paletteCount, ldataOffset);
        var sprites = ReadSprites(data, spriteTableOffset, spriteCount, ldataOffset, tdataOffset);

        return new SffFile(data, sprites, palettes);
    }

    public SffSprite? Find(int group, int number) =>
        _spritesById.TryGetValue((group, number), out var sprite) ? sprite : null;

    public SffPalette GetPalette(SffSprite sprite) => Palettes[sprite.PaletteIndex];

    public SffPalette? FindPalette(int group, int number)
    {
        int index = PaletteIndexOf(group, number);
        return index >= 0 ? Palettes[index] : null;
    }

    // -1 if the file doesn't have that palette
    public int PaletteIndexOf(int group, int number)
    {
        for (int i = 0; i < Palettes.Count; i++)
        {
            if (Palettes[i].Group == group && Palettes[i].Number == number)
                return i;
        }
        return -1;
    }

    // Gives back one palette index per pixel, row by row from the top-left.
    // Index 0 is always the see-through colour.
    public byte[] GetPixels(SffSprite sprite)
    {
        int pixelCount = sprite.Width * sprite.Height;
        if (pixelCount == 0)
            return Array.Empty<byte>();

        if (sprite.DataLength < 4)
            throw new InvalidDataException($"Sprite {sprite.Group},{sprite.Number} has no image data.");

        // each block starts with its uncompressed size - we already know that from width x height
        var block = _data.AsSpan(sprite.DataStart + 4, sprite.DataLength - 4);

        return sprite.Format switch
        {
            SffCompression.Lz5 => Lz5Decoder.Decode(block, pixelCount),
            SffCompression.Rle8 => Rle8Decoder.Decode(block, pixelCount),
            _ => throw new NotSupportedException(
                $"Sprite {sprite.Group},{sprite.Number} uses {sprite.Format} compression, which isn't handled yet.")
        };
    }

    private static List<SffSprite> ReadSprites(byte[] data, int tableOffset, int count, int ldataOffset, int tdataOffset)
    {
        var nodes = new SpriteNode[count];
        for (int i = 0; i < count; i++)
        {
            var node = data.AsSpan(tableOffset + i * SpriteNodeSize, SpriteNodeSize);
            nodes[i] = new SpriteNode(
                Group: ReadUShort(node, 0),
                Number: ReadUShort(node, 2),
                Width: ReadUShort(node, 4),
                Height: ReadUShort(node, 6),
                AxisX: BinaryPrimitives.ReadInt16LittleEndian(node.Slice(8)),
                AxisY: BinaryPrimitives.ReadInt16LittleEndian(node.Slice(10)),
                LinkedIndex: ReadUShort(node, 12),
                Format: (SffCompression)node[14],
                DataOffset: ReadInt(node, 16),
                DataLength: ReadInt(node, 20),
                PaletteIndex: ReadUShort(node, 24),
                InTData: (ReadUShort(node, 26) & 1) != 0);
        }

        var sprites = new List<SffSprite>(count);
        foreach (var node in nodes)
        {
            // a linked sprite has no data of its own - it reuses the image of another sprite,
            // but keeps its own id, axis and palette
            var source = node.DataLength == 0 ? nodes[node.LinkedIndex] : node;
            int dataStart = (source.InTData ? tdataOffset : ldataOffset) + source.DataOffset;

            sprites.Add(new SffSprite(
                node.Group, node.Number,
                source.Width, source.Height,
                node.AxisX, node.AxisY,
                source.Format, node.PaletteIndex,
                dataStart, source.DataLength));
        }

        return sprites;
    }

    private static List<SffPalette> ReadPalettes(byte[] data, int tableOffset, int count, int ldataOffset)
    {
        var nodes = new PaletteNode[count];
        for (int i = 0; i < count; i++)
        {
            var node = data.AsSpan(tableOffset + i * PaletteNodeSize, PaletteNodeSize);
            nodes[i] = new PaletteNode(
                Group: ReadUShort(node, 0),
                Number: ReadUShort(node, 2),
                ColourCount: ReadUShort(node, 4),
                LinkedIndex: ReadUShort(node, 6),
                DataOffset: ReadInt(node, 8),
                DataLength: ReadInt(node, 12));
        }

        var palettes = new List<SffPalette>(count);
        foreach (var node in nodes)
        {
            // palettes can be linked the same way sprites can
            var source = node.DataLength == 0 ? nodes[node.LinkedIndex] : node;
            int start = ldataOffset + source.DataOffset;

            var colours = new SffColour[source.ColourCount];
            for (int c = 0; c < colours.Length; c++)
            {
                int at = start + c * 4;
                colours[c] = new SffColour(data[at], data[at + 1], data[at + 2]);
            }

            palettes.Add(new SffPalette(node.Group, node.Number, colours));
        }

        return palettes;
    }

    private static int ReadUShort(ReadOnlySpan<byte> span, int offset) =>
        BinaryPrimitives.ReadUInt16LittleEndian(span.Slice(offset));

    private static int ReadInt(ReadOnlySpan<byte> span, int offset) =>
        (int)BinaryPrimitives.ReadUInt32LittleEndian(span.Slice(offset));

    // raw table entries, only used while loading
    private readonly record struct SpriteNode(
        int Group, int Number, int Width, int Height, int AxisX, int AxisY, int LinkedIndex,
        SffCompression Format, int DataOffset, int DataLength, int PaletteIndex, bool InTData);

    private readonly record struct PaletteNode(
        int Group, int Number, int ColourCount, int LinkedIndex, int DataOffset, int DataLength);
}
