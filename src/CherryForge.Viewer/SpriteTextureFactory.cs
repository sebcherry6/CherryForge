using CherryForge.Core.Sff;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Viewer;

// Turns a sprite's palette indices into a normal RGBA texture.
// Doing it on the CPU is fine for a viewer. Later on a palette shader will be better,
// so palette swaps don't mean rebuilding every texture.
internal static class SpriteTextureFactory
{
    public static Texture2D? Create(GraphicsDevice device, SffFile sff, SffSprite sprite)
    {
        if (sprite.Width == 0 || sprite.Height == 0)
            return null;

        byte[] indices = sff.GetPixels(sprite);
        var palette = sff.GetPalette(sprite);
        var pixels = new Color[indices.Length];

        for (int i = 0; i < indices.Length; i++)
        {
            int index = indices[i];

            // index 0 is see-through, and default(Color) is already transparent
            if (index == 0 || index >= palette.Colours.Count)
                continue;

            var colour = palette.Colours[index];
            pixels[i] = new Color(colour.R, colour.G, colour.B);
        }

        var texture = new Texture2D(device, sprite.Width, sprite.Height);
        texture.SetData(pixels);
        return texture;
    }
}
