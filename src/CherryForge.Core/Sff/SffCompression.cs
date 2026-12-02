namespace CherryForge.Core.Sff;

// The format byte from each sprite node. Only Rle8 and Lz5 are decoded so far -
// the original stages are all Rle8.
public enum SffCompression : byte
{
    Raw = 0,
    Invalid = 1,
    Rle8 = 2,
    Rle5 = 3,
    Lz5 = 4,
    Png8 = 10,
    Png24 = 11,
    Png32 = 12
}
