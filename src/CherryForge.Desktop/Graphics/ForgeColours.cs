using CherryForge.Branding;
using Microsoft.Xna.Framework;

namespace CherryForge.Desktop.Graphics;

// CherryForge's own palette - dark industrial, lit by molten metal.
// WebCherry's colours (BrandColours) are only used for the studio mark and the cherry itself.
public static class ForgeColours
{
    public static readonly Color Obsidian = new(0x0D, 0x0B, 0x0D); // #0D0B0D backgrounds - near black
    public static readonly Color Steel = new(0xCF, 0xC6, 0xBA);    // #CFC6BA text - bone, not white
    public static readonly Color Molten = new(0xE4, 0x45, 0x1F);   // #E4451F accents, energy, the Forge Meter
    public static readonly Color Ember = new(0xFF, 0x8A, 0x3D);    // #FF8A3D highlights and sparks
    public static readonly Color Heat = new(0xFF, 0xD8, 0x9A);     // #FFD89A the white-hot core of a spark
    public static readonly Color Blood = new(0x8E, 0x0B, 0x12);    // #8E0B12 dried-blood red: low health, panels, slashes
    public static readonly Color Gore = new(0x4A, 0x04, 0x08);     // #4A0408 the darkest red, for shadows and borders
    public static readonly Color Rust = new(0x5A, 0x2A, 0x18);     // #5A2A18 old iron

    // the cherry stays WebCherry crimson wherever it shows up
    public static Color Cherry => BrandColours.PrimaryAccent;
}
