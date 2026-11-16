using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Plain shapes for the HUD, menus, sparks and debug boxes - all drawn with a couple of tiny textures.
public sealed class Primitives : IDisposable
{
    public Texture2D Pixel { get; }

    // white dot that fades out towards the edge, for glows and sparks
    public Texture2D SoftCircle { get; }

    // solid anti-aliased dot
    public Texture2D Circle { get; }

    public Primitives(GraphicsDevice device)
    {
        Pixel = new Texture2D(device, 1, 1);
        Pixel.SetData(new[] { Color.White });

        SoftCircle = MakeCircle(device, 64, soft: true);
        Circle = MakeCircle(device, 32, soft: false);
    }

    public void Rect(SpriteBatch batch, float x, float y, float width, float height, Color colour) =>
        batch.Draw(Pixel, new Vector2(x, y), null, colour, 0f, Vector2.Zero, new Vector2(width, height), SpriteEffects.None, 0f);

    public void Outline(SpriteBatch batch, float x, float y, float width, float height, Color colour, float thickness = 1f)
    {
        Rect(batch, x, y, width, thickness, colour);
        Rect(batch, x, y + height - thickness, width, thickness, colour);
        Rect(batch, x, y, thickness, height, colour);
        Rect(batch, x + width - thickness, y, thickness, height, colour);
    }

    public void Line(SpriteBatch batch, Vector2 from, Vector2 to, Color colour, float thickness = 1f)
    {
        var delta = to - from;
        batch.Draw(Pixel, from, null, colour, MathF.Atan2(delta.Y, delta.X), new Vector2(0f, 0.5f),
            new Vector2(delta.Length(), thickness), SpriteEffects.None, 0f);
    }

    public void Dot(SpriteBatch batch, Vector2 centre, float radius, Color colour, bool soft = false)
    {
        var texture = soft ? SoftCircle : Circle;
        float scale = radius * 2f / texture.Width;
        batch.Draw(texture, centre, null, colour, 0f, new Vector2(texture.Width / 2f), scale, SpriteEffects.None, 0f);
    }

    public void Dispose()
    {
        Pixel.Dispose();
        SoftCircle.Dispose();
        Circle.Dispose();
    }

    // colours are premultiplied, which is what SpriteBatch's default blend expects
    private static Texture2D MakeCircle(GraphicsDevice device, int size, bool soft)
    {
        var pixels = new Color[size * size];
        float radius = size / 2f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(radius));
                float alpha = soft
                    ? MathF.Pow(Math.Clamp(1f - distance / radius, 0f, 1f), 1.6f)
                    : Math.Clamp(radius - distance, 0f, 1f);
                pixels[y * size + x] = Color.White * alpha;
            }
        }

        var texture = new Texture2D(device, size, size);
        texture.SetData(pixels);
        return texture;
    }
}
