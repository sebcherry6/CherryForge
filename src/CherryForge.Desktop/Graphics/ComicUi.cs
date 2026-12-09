using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// The comic-book look for menus and the HUD: slanted panels with thick ink borders and a hard drop shadow,
// starbursts, speed lines and halftone dots - shapes SpriteBatch can't draw, so this draws its own triangles.
//
// Use it inside a SpriteBatch Begin/End: queue shapes, then Flush() - they're drawn straight away, which puts
// them UNDER anything that batch draws (SpriteBatch waits until End to draw). So: shapes first, then the text
// and sprites that go on them.
public sealed class ComicUi : IDisposable
{
    public static readonly Color Ink = new(10, 8, 12);

    private readonly GraphicsDevice _device;
    private readonly BasicEffect _effect;
    private readonly List<VertexPositionColor> _vertices = new();
    private Matrix _transform = Matrix.Identity;

    public ComicUi(GraphicsDevice device)
    {
        _device = device;
        _effect = new BasicEffect(device) { VertexColorEnabled = true, TextureEnabled = false, LightingEnabled = false };
    }

    // the same transform the SpriteBatch it sits in uses (the canvas transform, usually)
    public void Begin(Matrix transform)
    {
        _transform = transform;
        _vertices.Clear();
    }

    public void Flush()
    {
        if (_vertices.Count == 0)
            return;
        var viewport = _device.Viewport;
        _effect.World = _transform;
        _effect.View = Matrix.Identity;
        _effect.Projection = Matrix.CreateOrthographicOffCenter(0, viewport.Width, viewport.Height, 0, 0, 1);
        _device.BlendState = BlendState.AlphaBlend;
        _device.RasterizerState = RasterizerState.CullNone;
        _device.DepthStencilState = DepthStencilState.None;

        var vertices = _vertices.ToArray();
        foreach (var pass in _effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            // in chunks - some graphics cards draw at most 65535 triangles a call
            for (int start = 0; start < vertices.Length; start += 60000)
            {
                int count = Math.Min(60000, vertices.Length - start);
                _device.DrawUserPrimitives(PrimitiveType.TriangleList, vertices, start, count / 3);
            }
        }
        _vertices.Clear();
    }

    // ---- shapes ------------------------------------------------------------------------------------

    public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color colour)
    {
        _vertices.Add(new VertexPositionColor(new Vector3(a, 0), colour));
        _vertices.Add(new VertexPositionColor(new Vector3(b, 0), colour));
        _vertices.Add(new VertexPositionColor(new Vector3(c, 0), colour));
    }

    public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colour)
    {
        Triangle(a, b, c, colour);
        Triangle(a, c, d, colour);
    }

    // a box leaning over by "slant" pixels (top edge pushed right), like a comic caption
    public void Slanted(float x, float y, float width, float height, float slant, Color colour) =>
        Quad(new(x + slant, y), new(x + width + slant, y), new(x + width, y + height), new(x, y + height), colour);

    // a slanted panel: a hard shadow, the ink border, then the fill
    public void Panel(float x, float y, float width, float height, float slant, Color fill, float border = 3,
        float shadow = 6, Color? ink = null)
    {
        var line = ink ?? Ink;
        if (shadow > 0)
            Slanted(x + shadow, y + shadow, width, height, slant, Color.Black * 0.65f);
        Slanted(x - border, y - border, width + border * 2, height + border * 2, slant, line);
        Slanted(x, y, width, height, slant, fill);
    }

    // part of a slanted panel filled from one end - for bars. from = 0-1 where the fill starts, to = where it ends
    public void SlantedPart(float x, float y, float width, float height, float slant, float from, float to, Color colour)
    {
        if (to <= from)
            return;
        float l = x + width * from, r = x + width * to;
        Quad(new(l + slant, y), new(r + slant, y), new(r, y + height), new(l, y + height), colour);
    }

    // a starburst: points sticking out between inner and outer radius, with an ink rim
    public void Burst(Vector2 centre, float inner, float outer, int points, float turn, Color fill, float border = 4)
    {
        Star(centre, inner + border, outer + border * 1.6f, points, turn, Ink);
        Star(centre, inner, outer, points, turn, fill);
    }

    private void Star(Vector2 centre, float inner, float outer, int points, float turn, Color colour)
    {
        int n = points * 2;
        for (int i = 0; i < n; i++)
        {
            float a0 = turn + i * MathF.Tau / n, a1 = turn + (i + 1) * MathF.Tau / n;
            float r0 = i % 2 == 0 ? outer : inner, r1 = i % 2 == 0 ? inner : outer;
            Triangle(centre, centre + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * r0,
                centre + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * r1, colour);
        }
    }

    // thin wedges radiating out from a point - the "whoosh" behind a title or a big hit
    public void SpeedLines(Vector2 centre, float inner, float outer, int count, float turn, Color colour, float spread = 0.018f)
    {
        for (int i = 0; i < count; i++)
        {
            // uneven, like they were inked by hand
            float jitter = MathF.Sin(i * 12.9898f) * 0.5f + 0.5f;
            float a = turn + i * MathF.Tau / count + jitter * 0.08f;
            float r = inner + (outer - inner) * (0.55f + 0.45f * jitter);
            var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
            var side = new Vector2(-dir.Y, dir.X) * r * spread;
            Triangle(centre + dir * inner, centre + dir * r + side, centre + dir * r - side, colour);
        }
    }

    // halftone dots across an area, growing from nothing at one side to "size" at the other -
    // the printed-comic shading. angle = which way they grow (0 = left to right)
    public void Halftone(float x, float y, float width, float height, float spacing, float size, float angle, Color colour)
    {
        var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        float span = MathF.Abs(dir.X) * width + MathF.Abs(dir.Y) * height;
        float start = Vector2.Dot(new Vector2(x + (dir.X < 0 ? width : 0), y + (dir.Y < 0 ? height : 0)), dir);
        for (float dy = 0; dy < height; dy += spacing)
        {
            // every other row shifted half a dot, like a print screen
            float shift = (int)(dy / spacing) % 2 == 0 ? 0 : spacing / 2;
            for (float dx = shift; dx < width; dx += spacing)
            {
                var p = new Vector2(x + dx, y + dy);
                float t = Math.Clamp((Vector2.Dot(p, dir) - start) / span, 0, 1);
                float r = size * t;
                if (r > 0.4f)
                    Dot(p, r, colour, 6);
            }
        }
    }

    public void Dot(Vector2 centre, float radius, Color colour, int sides = 12)
    {
        for (int i = 0; i < sides; i++)
        {
            float a0 = i * MathF.Tau / sides, a1 = (i + 1) * MathF.Tau / sides;
            Triangle(centre, centre + new Vector2(MathF.Cos(a0), MathF.Sin(a0)) * radius,
                centre + new Vector2(MathF.Cos(a1), MathF.Sin(a1)) * radius, colour);
        }
    }

    public void Dispose() => _effect.Dispose();
}

// Comic lettering: thick ink round the letters and a solid extruded side, so words look cut out and
// standing off the page.
public static class ComicText
{
    // centre = where the middle of the face goes; depth = how far the 3D side reaches, down and right
    public static void Extruded(SpriteBatch batch, BitmapFont font, string text, Vector2 centre, Color face, Color side,
        float scale = 1f, float depth = 6f, float ink = 3f)
    {
        // the side: the letters stacked back along the diagonal
        for (float d = depth; d > 0; d -= 1f)
            Outline(batch, font, text, centre + new Vector2(d, d), ComicUi.Ink, scale, ink);
        for (float d = depth; d > 0; d -= 1f)
            font.DrawCentred(batch, text, centre + new Vector2(d, d), side, scale);
        Outline(batch, font, text, centre, ComicUi.Ink, scale, ink);
        font.DrawCentred(batch, text, centre, face, scale);
    }

    // the same, from the left edge rather than the middle
    public static void ExtrudedLeft(SpriteBatch batch, BitmapFont font, string text, Vector2 topLeft, Color face, Color side,
        float scale = 1f, float depth = 4f, float ink = 2f)
    {
        var size = font.Measure(text, scale);
        Extruded(batch, font, text, topLeft + size / 2, face, side, scale, depth, ink);
    }

    // just the ink, for small text that only needs to stand out
    public static void Inked(SpriteBatch batch, BitmapFont font, string text, Vector2 centre, Color face, float scale = 1f, float ink = 2f)
    {
        Outline(batch, font, text, centre, ComicUi.Ink, scale, ink);
        font.DrawCentred(batch, text, centre, face, scale);
    }

    public static void InkedLeft(SpriteBatch batch, BitmapFont font, string text, Vector2 topLeft, Color face, float scale = 1f, float ink = 2f)
    {
        var size = font.Measure(text, scale);
        Inked(batch, font, text, topLeft + size / 2, face, scale, ink);
    }

    private static void Outline(SpriteBatch batch, BitmapFont font, string text, Vector2 centre, Color colour, float scale, float ink)
    {
        for (int i = 0; i < 8; i++)
        {
            float a = i * MathF.Tau / 8;
            font.DrawCentred(batch, text, centre + new Vector2(MathF.Cos(a), MathF.Sin(a)) * ink, colour, scale);
        }
    }
}
