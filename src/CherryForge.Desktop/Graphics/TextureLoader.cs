using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Loads a PNG from disk as a texture ready for SpriteBatch.
// PNGs come in with straight alpha, but SpriteBatch's default blend expects premultiplied alpha -
// without converting, see-through edges come out too bright.
public static class TextureLoader
{
    public static Texture2D LoadPng(GraphicsDevice device, string path)
    {
        Texture2D texture;
        using (var stream = File.OpenRead(path))
            texture = Texture2D.FromStream(device, stream);

        var pixels = new Color[texture.Width * texture.Height];
        texture.GetData(pixels);
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.FromNonPremultiplied(pixels[i].R, pixels[i].G, pixels[i].B, pixels[i].A);
        texture.SetData(pixels);

        return texture;
    }
}
