using CherryForge.Core.Sff;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Turns SFF sprites into textures the first time they're drawn and keeps them.
// The same sprite can end up as a few textures - one per palette (P1 and P2 colours),
// and stages can draw colour 0 as solid instead of see-through.
public sealed class SpriteTextureCache : IDisposable
{
    private readonly GraphicsDevice _device;
    private readonly Dictionary<(SffFile File, SffSprite Sprite, SffPalette Palette, bool Transparent), Texture2D?> _textures = new();

    public SpriteTextureCache(GraphicsDevice device) => _device = device;

    // null when the sprite is empty or uses a compression that isn't supported yet
    public Texture2D? Get(SffFile file, SffSprite sprite, SffPalette palette, bool colourZeroIsTransparent = true)
    {
        var key = (file, sprite, palette, colourZeroIsTransparent);
        if (!_textures.TryGetValue(key, out var texture))
        {
            texture = Create(file, sprite, palette, colourZeroIsTransparent);
            _textures[key] = texture;
        }
        return texture;
    }

    public void Dispose()
    {
        foreach (var texture in _textures.Values)
            texture?.Dispose();
        _textures.Clear();
    }

    private Texture2D? Create(SffFile file, SffSprite sprite, SffPalette palette, bool colourZeroIsTransparent)
    {
        if (sprite.Width == 0 || sprite.Height == 0)
            return null;

        byte[] indices;
        try
        {
            indices = file.GetPixels(sprite);
        }
        catch (Exception e) when (e is NotSupportedException or InvalidDataException or IndexOutOfRangeException)
        {
            return null;
        }

        var pixels = new Color[indices.Length];
        for (int i = 0; i < indices.Length; i++)
        {
            int index = indices[i];

            // default(Color) is fully transparent
            if ((index == 0 && colourZeroIsTransparent) || index >= palette.Colours.Count)
                continue;

            var colour = palette.Colours[index];
            pixels[i] = new Color(colour.R, colour.G, colour.B);
        }

        var texture = new Texture2D(_device, sprite.Width, sprite.Height);
        texture.SetData(pixels);
        return texture;
    }
}
