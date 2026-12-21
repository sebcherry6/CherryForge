using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// The flat half of the dark metal look, for the menus that don't need real 3D (MetalUi does the 3D bits):
// gunmetal plates lit from above with a bright lip and a shadowed foot, targeting rings, light shafts and an
// LED dot grid - shapes SpriteBatch can't draw, so this draws its own triangles. (It started out drawing
// comic-book panels, hence the name.)
//
// Use it inside a SpriteBatch Begin/End: queue shapes, then Flush() - they're drawn straight away, which puts
// them UNDER anything that batch draws (SpriteBatch waits until End to draw). So: shapes first, then the text
// and sprites that go on them.
public sealed class ComicUi : IDisposable
{
    // the near-black round the edge of everything
    public static readonly Color Ink = new(6, 7, 10);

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

    public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color colour) => Triangle(a, b, c, colour, colour, colour);

    public void Triangle(Vector2 a, Vector2 b, Vector2 c, Color ca, Color cb, Color cc)
    {
        _vertices.Add(new VertexPositionColor(new Vector3(a, 0), ca));
        _vertices.Add(new VertexPositionColor(new Vector3(b, 0), cb));
        _vertices.Add(new VertexPositionColor(new Vector3(c, 0), cc));
    }

    public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color colour) => Quad(a, b, c, d, colour, colour, colour, colour);

    // a colour at each corner, blended across
    public void Quad(Vector2 a, Vector2 b, Vector2 c, Vector2 d, Color ca, Color cb, Color cc, Color cd)
    {
        Triangle(a, b, c, ca, cb, cc);
        Triangle(a, c, d, ca, cc, cd);
    }

    // a box leaning over by "slant" pixels (top edge pushed right) - an angled plate
    public void Slanted(float x, float y, float width, float height, float slant, Color colour) =>
        Quad(new(x + slant, y), new(x + width + slant, y), new(x + width, y + height), new(x, y + height), colour);

    // a band across a slanted box, from "from" to "to" of the way down it (0 = top, 1 = bottom)
    private void SlantedBand(float x, float y, float width, float height, float slant, float from, float to, Color top, Color bottom)
    {
        float y0 = y + height * from, y1 = y + height * to;
        float s0 = slant * (1 - from), s1 = slant * (1 - to);
        Quad(new(x + s0, y0), new(x + width + s0, y0), new(x + width + s1, y1), new(x + s1, y1), top, top, bottom, bottom);
    }

    // A gunmetal plate: a soft shadow, a dark rim, the face lit from above (lighter at the top, darker at the
    // foot) with a bright lip along its top edge and a shadow along the bottom. A dark fill colour is taken as
    // a hint - the plate turns gunmetal with a touch of it left in - while a bright one (something selected)
    // stays as it is. ink, if given, lights the plate's foot in that colour.
    public void Panel(float x, float y, float width, float height, float slant, Color fill, float border = 3,
        float shadow = 6, Color? ink = null)
    {
        if (shadow > 0)
        {
            Slanted(x + shadow * 0.3f, y + shadow * 0.9f, width, height, slant, Color.Black * 0.32f);
            Slanted(x + shadow * 0.15f, y + shadow * 0.45f, width, height, slant, Color.Black * 0.3f);
        }
        var plate = Plate(fill);
        Slanted(x - border, y - border, width + border * 2, height + border * 2, slant, Ink * (plate.A / 255f));
        SlantedBand(x, y, width, height, slant, 0f, 1f, Shade(plate, 1.22f), Shade(plate, 0.62f));
        float lip = Math.Min(0.18f, 2f / Math.Max(1f, height));
        SlantedBand(x, y, width, height, slant, 0f, lip, Color.White * (0.2f * plate.A / 255f), Color.White * (0.06f * plate.A / 255f));
        SlantedBand(x, y, width, height, slant, 1f - lip * 1.3f, 1f, Color.Black * 0.0f, Color.Black * (0.4f * plate.A / 255f));
        if (ink is { } glow)
            SlantedBand(x, y, width, height, slant, 1f - lip * 1.5f, 1f, glow, glow);
    }

    // part of a slanted panel filled from one end - for bars. from = 0-1 where the fill starts, to = where it ends.
    // Lit like a tube: brighter along the top.
    public void SlantedPart(float x, float y, float width, float height, float slant, float from, float to, Color colour)
    {
        if (to <= from)
            return;
        float l = x + width * from, r = x + width * to;
        var top = Shade(colour, 1.3f);
        Quad(new(l + slant, y), new(r + slant, y), new(r, y + height), new(l, y + height), top, top, Shade(colour, 0.8f), Shade(colour, 0.8f));
    }

    // A targeting ring (it was a comic starburst): a dark disc, a ring of segments between inner and outer turned
    // by "turn", and a thin ring round the outside. points = how many segments.
    public void Burst(Vector2 centre, float inner, float outer, int points, float turn, Color fill, float border = 4)
    {
        float alpha = fill.A / 255f;
        Dot(centre, inner, Ink * (0.85f * alpha), 32);
        float r0 = inner + (outer - inner) * 0.15f, r1 = inner + (outer - inner) * 0.6f;
        int count = Math.Max(3, points);
        float slot = MathF.Tau / count;
        for (int i = 0; i < count; i++)
        {
            float a0 = turn + i * slot, a1 = a0 + slot * 0.68f;
            Arc(centre, r0, r1, a0, a1, Shade(fill, 1.25f), fill);
        }
        Arc(centre, outer - Math.Max(1f, border * 0.35f), outer, 0, MathF.Tau, fill * 0.6f, fill * 0.6f, 48);
    }

    // a band of a ring between two radii and two angles
    private void Arc(Vector2 centre, float r0, float r1, float a0, float a1, Color innerColour, Color outerColour, int steps = 6)
    {
        for (int s = 0; s < steps; s++)
        {
            float t0 = a0 + (a1 - a0) * s / steps, t1 = a0 + (a1 - a0) * (s + 1) / steps;
            var d0 = new Vector2(MathF.Cos(t0), MathF.Sin(t0));
            var d1 = new Vector2(MathF.Cos(t1), MathF.Sin(t1));
            Quad(centre + d0 * r0, centre + d1 * r0, centre + d1 * r1, centre + d0 * r1, innerColour, innerColour, outerColour, outerColour);
        }
    }

    // thin shafts of light raying out from a point, fading as they go - behind a title or a big hit
    public void SpeedLines(Vector2 centre, float inner, float outer, int count, float turn, Color colour, float spread = 0.018f)
    {
        for (int i = 0; i < count; i++)
        {
            float jitter = MathF.Sin(i * 12.9898f) * 0.5f + 0.5f;
            float a = turn + i * MathF.Tau / count + jitter * 0.08f;
            float r = inner + (outer - inner) * (0.55f + 0.45f * jitter);
            var dir = new Vector2(MathF.Cos(a), MathF.Sin(a));
            var side = new Vector2(-dir.Y, dir.X) * r * spread * 0.7f;
            Triangle(centre + dir * inner, centre + dir * r + side, centre + dir * r - side, colour, Color.Transparent, Color.Transparent);
        }
    }

    // An LED grid: square dots across an area, growing from nothing at one side to "size" at the other.
    // angle = which way they grow (0 = left to right)
    public void Halftone(float x, float y, float width, float height, float spacing, float size, float angle, Color colour)
    {
        var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
        float span = MathF.Abs(dir.X) * width + MathF.Abs(dir.Y) * height;
        float start = Vector2.Dot(new Vector2(x + (dir.X < 0 ? width : 0), y + (dir.Y < 0 ? height : 0)), dir);
        for (float dy = 0; dy < height; dy += spacing)
        {
            for (float dx = 0; dx < width; dx += spacing)
            {
                var p = new Vector2(x + dx, y + dy);
                float t = Math.Clamp((Vector2.Dot(p, dir) - start) / span, 0, 1);
                float r = size * t * 0.8f;
                if (r > 0.4f)
                    Quad(p + new Vector2(-r, -r), p + new Vector2(r, -r), p + new Vector2(r, r), p + new Vector2(-r, r), colour);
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

    // ---- colour --------------------------------------------------------------------------------------

    // A panel colour as a metal plate: dark colours (all the old dried-blood captions) become gunmetal with a
    // quarter of their own colour left in; bright ones are left alone. Colours here are premultiplied.
    internal static Color Plate(Color fill)
    {
        float a = fill.A / 255f;
        if (a <= 0f)
            return fill;
        float r = fill.R / a, g = fill.G / a, b = fill.B / a;
        if (Math.Max(r, Math.Max(g, b)) >= 90f)
            return fill;
        float level = 0.3f * r + 0.59f * g + 0.11f * b;
        var grey = new Vector3(level + 16f, level + 19f, level + 25f);
        var mixed = Vector3.Lerp(grey, new Vector3(r, g, b), 0.25f) / 255f;
        return new Color(mixed) * a;
    }

    // brighter or darker, keeping alpha
    internal static Color Shade(Color colour, float by) => new(
        (int)Math.Min(255f, colour.R * by), (int)Math.Min(255f, colour.G * by), (int)Math.Min(255f, colour.B * by), colour.A);

    public void Dispose() => _effect.Dispose();
}

// Lettering for the dark metal look: titles in brushed chrome with a coloured glow behind (once UseChrome has
// been told which font to swap), and an outline for smaller text. (Named for the comic lettering it replaced.)
public static class ComicText
{
    private static BitmapFont? _plain;
    private static BitmapFont? _chrome;

    // anything set in "plain" through Extruded comes out in "chrome" instead (same sizes, same spacing)
    public static void UseChrome(BitmapFont plain, BitmapFont chrome)
    {
        _plain = plain;
        _chrome = chrome;
    }

    // centre = where the middle of the face goes; side = the glow's colour; depth = how far the shadow drops
    public static void Extruded(SpriteBatch batch, BitmapFont font, string text, Vector2 centre, Color face, Color side,
        float scale = 1f, float depth = 6f, float ink = 3f)
    {
        float alpha = face.A / 255f;
        // a soft shadow under it
        font.DrawCentred(batch, text, centre + new Vector2(depth * 0.15f, depth * 0.8f), Color.Black * (0.45f * alpha), scale);
        font.DrawCentred(batch, text, centre + new Vector2(depth * 0.3f, depth * 1.3f), Color.Black * (0.25f * alpha), scale);
        // the glow, added on (no alpha, so it adds rather than covers)
        var glow = Brightest(side) * (0.2f * alpha);
        glow.A = 0;
        for (int i = 0; i < 8; i++)
        {
            float a = i * MathF.Tau / 8;
            font.DrawCentred(batch, text, centre + new Vector2(MathF.Cos(a), MathF.Sin(a)) * (ink + 3f), glow, scale);
        }
        if (font == _plain && _chrome != null)
            _chrome.DrawCentred(batch, text, centre, Brightest(face) * alpha, scale);
        else
        {
            Outline(batch, font, text, centre, ComicUi.Ink * alpha, scale, ink);
            font.DrawCentred(batch, text, centre, face, scale);
        }
    }

    // the same, from the left edge rather than the middle
    public static void ExtrudedLeft(SpriteBatch batch, BitmapFont font, string text, Vector2 topLeft, Color face, Color side,
        float scale = 1f, float depth = 4f, float ink = 2f)
    {
        var size = font.Measure(text, scale);
        Extruded(batch, font, text, topLeft + size / 2, face, side, scale, depth, ink);
    }

    // just an outline, for small text that only needs to stand out
    public static void Inked(SpriteBatch batch, BitmapFont font, string text, Vector2 centre, Color face, float scale = 1f, float ink = 2f)
    {
        Outline(batch, font, text, centre, ComicUi.Ink * (face.A / 255f), scale, ink);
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

    // a colour at full strength: its own hue, brightest channel turned right up, opaque (chrome is tinted
    // by it, so bone or steel comes out as plain chrome and ember as hot metal)
    private static Color Brightest(Color colour)
    {
        float a = colour.A / 255f;
        if (a <= 0f)
            return Color.White;
        float r = colour.R / a, g = colour.G / a, b = colour.B / a;
        float top = Math.Max(r, Math.Max(g, b));
        if (top <= 1f)
            return Color.White;
        float k = 255f / top;
        return new Color((int)Math.Min(255f, r * k), (int)Math.Min(255f, g * k), (int)Math.Min(255f, b * k), 255);
    }
}
