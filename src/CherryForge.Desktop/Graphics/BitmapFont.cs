using CherryForge.Core.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// A font baked into a PNG (white glyphs) plus a .txt listing where each character is.
// Saves needing the MonoGame content pipeline just to draw some text.
//
// .txt layout:
//   lineheight ascent
//   char x y width height offsetx offsety advance     <- one line per character
public sealed class BitmapFont : IDisposable
{
    private readonly Texture2D _texture;
    private readonly Dictionary<char, Glyph> _glyphs;

    public int LineHeight { get; }

    private BitmapFont(Texture2D texture, Dictionary<char, Glyph> glyphs, int lineHeight)
    {
        _texture = texture;
        _glyphs = glyphs;
        LineHeight = lineHeight;
    }

    // basePath without the extension, e.g. content/fonts/inter-bold-20
    public static BitmapFont Load(GraphicsDevice device, string basePath)
    {
        Texture2D texture;
        using (var stream = File.OpenRead(basePath + ".png"))
            texture = Texture2D.FromStream(device, stream);
        Premultiply(texture);

        var glyphs = new Dictionary<char, Glyph>();
        int lineHeight = 0;

        foreach (var rawLine in File.ReadLines(basePath + ".txt"))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;

            var numbers = line.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(n => MugenText.TryParseInt(n, out int v) ? v : 0)
                .ToArray();

            if (numbers.Length == 2 && lineHeight == 0)
                lineHeight = numbers[0];
            else if (numbers.Length >= 8)
                glyphs[(char)numbers[0]] = new Glyph(
                    new Rectangle(numbers[1], numbers[2], numbers[3], numbers[4]),
                    numbers[5], numbers[6], numbers[7]);
        }

        return new BitmapFont(texture, glyphs, lineHeight);
    }

    public Vector2 Measure(string text, float scale = 1f)
    {
        float width = 0;
        foreach (char c in text)
        {
            if (TryGetGlyph(c, out var glyph))
                width += glyph.Advance;
        }
        return new Vector2(width * scale, LineHeight * scale);
    }

    public void Draw(SpriteBatch batch, string text, Vector2 position, Color colour, float scale = 1f)
    {
        float x = position.X;
        foreach (char c in text)
        {
            if (!TryGetGlyph(c, out var glyph))
                continue;

            if (glyph.Source.Width > 0 && glyph.Source.Height > 0)
            {
                var at = new Vector2(x + glyph.OffsetX * scale, position.Y + glyph.OffsetY * scale);
                batch.Draw(_texture, at, glyph.Source, colour, 0f, Vector2.Zero, scale, SpriteEffects.None, 0f);
            }

            x += glyph.Advance * scale;
        }
    }

    public void DrawCentred(SpriteBatch batch, string text, Vector2 centre, Color colour, float scale = 1f) =>
        Draw(batch, text, centre - Measure(text, scale) / 2f, colour, scale);

    public void DrawRightAligned(SpriteBatch batch, string text, Vector2 topRight, Color colour, float scale = 1f) =>
        Draw(batch, text, topRight - new Vector2(Measure(text, scale).X, 0), colour, scale);

    public void Dispose() => _texture.Dispose();

    private bool TryGetGlyph(char c, out Glyph glyph) =>
        _glyphs.TryGetValue(c, out glyph) || _glyphs.TryGetValue('?', out glyph);

    // PNGs load with straight alpha, but SpriteBatch expects premultiplied - without this text gets bright edges
    private static void Premultiply(Texture2D texture)
    {
        var pixels = new Color[texture.Width * texture.Height];
        texture.GetData(pixels);
        for (int i = 0; i < pixels.Length; i++)
            pixels[i] = Color.FromNonPremultiplied(pixels[i].R, pixels[i].G, pixels[i].B, pixels[i].A);
        texture.SetData(pixels);
    }

    private readonly record struct Glyph(Rectangle Source, int OffsetX, int OffsetY, int Advance);
}
