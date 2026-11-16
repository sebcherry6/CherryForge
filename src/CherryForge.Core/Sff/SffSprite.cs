namespace CherryForge.Core.Sff;

// One entry from the sprite table. Group + Number is how AIR and CNS files refer to a sprite,
// e.g. 0,0 is the first standing frame.
// The axis is the sprite's anchor point (usually between the feet), measured from the top-left.
// DataStart/DataLength are already resolved to absolute file positions, and linked sprites
// already point at the data of the sprite they share an image with.
public sealed record SffSprite(
    int Group,
    int Number,
    int Width,
    int Height,
    int AxisX,
    int AxisY,
    SffCompression Format,
    int PaletteIndex,
    int DataStart,
    int DataLength);
