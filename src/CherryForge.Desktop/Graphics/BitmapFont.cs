using CherryForge.Core.Text;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// A font baked into a PNG (white glyphs) plus a .txt listing where each character is.
// Saves needing the MonoGame content pipeline just to draw some text.
//
// .txt layout:
//   lineheight ascent [size]
//   char x y width height offsetx offsety advance     <- one line per character
//
// size (thousandths, optional) shrinks everything the font draws: a font baked big for crisp edges can
// still take up the room the game's layouts were made for.
public sealed class BitmapFont : IDisposable
{
    private readonly Texture2D _texture;
    private readonly Dictionary<char, Glyph> _glyphs;
    private readonly float _size;

    public int LineHeight { get; }

    private BitmapFont(Texture2D texture, Dictionary<char, Glyph> glyphs, int lineHeight, float size)
    {
        _texture = texture;
        _glyphs = glyphs;
        _size = size;
        LineHeight = (int)MathF.Round(lineHeight * size);
    }

    // basePath without the extension, e.g. content/fonts/inter-bold-20
    public static BitmapFont Load(GraphicsDevice device, string basePath)
    {
        var texture = TextureLoader.LoadPng(device, basePath + ".png");

        var glyphs = new Dictionary<char, Glyph>();
        int lineHeight = 0;
        float size = 1f;

        foreach (var rawLine in File.ReadLines(basePath + ".txt"))
        {
            var line = rawLine.Trim();
            if (line.Length == 0 || line[0] == '#')
                continue;

            var numbers = line.Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Select(n => MugenText.TryParseInt(n, out int v) ? v : 0)
                .ToArray();

            if (numbers.Length is 2 or 3 && lineHeight == 0)
            {
                lineHeight = numbers[0];
                if (numbers.Length == 3 && numbers[2] > 0)
                    size = numbers[2] / 1000f;
            }
            else if (numbers.Length >= 8)
                glyphs[(char)numbers[0]] = new Glyph(
                    new Rectangle(numbers[1], numbers[2], numbers[3], numbers[4]),
                    numbers[5], numbers[6], numbers[7]);
        }

        return new BitmapFont(texture, glyphs, lineHeight, size);
    }

    public Vector2 Measure(string text, float scale = 1f)
    {
        float width = 0;
        foreach (char c in text)
        {
            if (TryGetGlyph(c, out var glyph))
                width += glyph.Advance;
        }
        return new Vector2(width * scale * _size, LineHeight * scale);
    }

    public void Draw(SpriteBatch batch, string text, Vector2 position, Color colour, float scale = 1f)
    {
        scale *= _size;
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

    // the atlas, for drawing letters yourself (MetalUi puts them on 3D plates)
    public Texture2D Texture => _texture;

    // lays text out from (0,0): each character's piece of the atlas, where its top-left goes and how big it is
    public void Layout(string text, float scale, List<(Rectangle Source, Vector2 At, Vector2 Size)> into)
    {
        into.Clear();
        scale *= _size;
        float x = 0;
        foreach (char c in text)
        {
            if (!TryGetGlyph(c, out var glyph))
                continue;
            if (glyph.Source.Width > 0 && glyph.Source.Height > 0)
                into.Add((glyph.Source, new Vector2(x + glyph.OffsetX * scale, glyph.OffsetY * scale),
                    new Vector2(glyph.Source.Width * scale, glyph.Source.Height * scale)));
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

    private readonly record struct Glyph(Rectangle Source, int OffsetX, int OffsetY, int Advance);
}
