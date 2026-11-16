using Microsoft.Xna.Framework;

namespace CherryForge.Branding;

// WebCherry brand colours - same palette as every other WebCherry app.
// Shared by the game and the sprite viewer (both projects link this file).
public static class BrandColours
{
    public static readonly Color Background = new(0x10, 0x11, 0x15);      // #101115
    public static readonly Color PrimaryAccent = new(0xE3, 0x32, 0x55);   // #E33255
    public static readonly Color SecondaryAccent = new(0xFF, 0x55, 0x75); // #FF5575
    public static readonly Color Text = new(0xE8, 0xE9, 0xEF);            // #E8E9EF
}
