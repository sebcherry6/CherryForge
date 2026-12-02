using CherryForge.Branding;
using Microsoft.Xna.Framework;

namespace CherryForge.Desktop.Graphics;

// CherryForge's own palette - dark industrial, lit by molten metal.
// WebCherry's colours (BrandColours) are only used for the studio mark and the cherry itself.
public static class ForgeColours
{
    public static readonly Color Obsidian = new(0x17, 0x17, 0x19); // #171719 backgrounds
    public static readonly Color Steel = new(0xD5, 0xD0, 0xC9);    // #D5D0C9 text
    public static readonly Color Molten = new(0xF0, 0x5B, 0x35);   // #F05B35 accents, energy, the Forge Meter
    public static readonly Color Ember = new(0xFF, 0x9A, 0x4D);    // #FF9A4D highlights and sparks
    public static readonly Color Heat = new(0xFF, 0xE0, 0xA8);     // #FFE0A8 the white-hot core of a spark

    // the cherry stays WebCherry crimson wherever it shows up
    public static Color Cherry => BrandColours.PrimaryAccent;
}
