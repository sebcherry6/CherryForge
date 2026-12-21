using System.Runtime.InteropServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// The dark metal look, in real 3D: bevelled gunmetal plates, channels sunk into them, glowing bars and
// lettering on the plates, all in perspective over the 1280x720 canvas (CanvasCamera). Set World to tilt a
// group of shapes and the whole panel leans back into the screen.
//
// Like ComicUi it draws straight away on Flush(), so it ends up under anything the SpriteBatch it sits in
// draws at End: shapes and their lettering first, then the batch's own text on top.
//
// Shapes are given as outlines in canvas pixels (convex, either way round); z is the depth they sit at,
// with less than 0 coming towards you.
public sealed class MetalUi : IDisposable
{
    public static readonly Color Gunmetal = new(50, 55, 63);
    public static readonly Color GunmetalDark = new(34, 37, 43);
    public static readonly Color Wall = new(30, 33, 38);
    public static readonly Color Recess = new(12, 14, 17);

    public enum Align { Left, Centre, Right }

    private static readonly Vector3 Forward = new(0f, 0f, -1f);

    // glows: colours are already multiplied by their alpha, so they just add on
    private static readonly BlendState Add = new()
    {
        ColorSourceBlend = Blend.One,
        AlphaSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.One,
        AlphaDestinationBlend = Blend.One
    };

    private struct Vertex : IVertexType
    {
        public Vector3 Position;
        public Vector3 Normal;
        public Color Colour;
        public Vector2 Uv;

        public Vertex(Vector3 position, Vector3 normal, Color colour, Vector2 uv)
        {
            Position = position;
            Normal = normal;
            Colour = colour;
            Uv = uv;
        }

        public static readonly VertexDeclaration Declaration = new(
            new VertexElement(0, VertexElementFormat.Vector3, VertexElementUsage.Position, 0),
            new VertexElement(12, VertexElementFormat.Vector3, VertexElementUsage.Normal, 0),
            new VertexElement(24, VertexElementFormat.Color, VertexElementUsage.Color, 0),
            new VertexElement(28, VertexElementFormat.Vector2, VertexElementUsage.TextureCoordinate, 0));

        VertexDeclaration IVertexType.VertexDeclaration => Declaration;
    }

    private readonly GraphicsDevice _device;
    private readonly BasicEffect _lit;       // the metal: lit, specular, brushed
    private readonly BasicEffect _flat;      // glowing fills and halos: no light at all
    private readonly BasicEffect _lettering; // text on the plates
    private readonly Texture2D _brushed;

    private readonly List<Vertex> _plates = new();
    private readonly List<Vertex> _lights = new();
    private readonly List<Vertex> _glows = new();
    private readonly List<Vertex> _letters = new();
    private readonly List<(Texture2D Texture, bool Glow, int Start, int Count)> _words = new();
    private readonly List<(Rectangle Source, Vector2 At, Vector2 Size)> _layout = new();
    private Vertex[] _buffer = new Vertex[4096];
    private Matrix _canvas = Matrix.Identity;

    // what the next shapes are turned by (CanvasCamera.Tilt), and pushed about by
    public Matrix World { get; set; } = Matrix.Identity;

    public MetalUi(GraphicsDevice device)
    {
        _device = device;
        _brushed = MakeBrushed(device);

        // a cold key light from the top left, a dim red one from underneath (it catches the bottom bevels -
        // the horror bit) and a blue fill from the right
        _lit = new BasicEffect(device)
        {
            VertexColorEnabled = true,
            TextureEnabled = true,
            Texture = _brushed,
            LightingEnabled = true,
            PreferPerPixelLighting = true,
            DiffuseColor = Vector3.One,
            SpecularColor = Vector3.One,
            SpecularPower = 24f,
            AmbientLightColor = new Vector3(0.20f, 0.21f, 0.24f)
        };
        SetLight(_lit.DirectionalLight0, new Vector3(0.35f, 0.75f, 0.56f), new Vector3(0.85f, 0.88f, 0.95f), new Vector3(0.7f, 0.72f, 0.78f));
        SetLight(_lit.DirectionalLight1, new Vector3(-0.1f, -0.95f, 0.3f), new Vector3(0.45f, 0.08f, 0.1f), new Vector3(0.4f, 0.05f, 0.06f));
        SetLight(_lit.DirectionalLight2, new Vector3(-0.8f, 0.2f, 0.55f), new Vector3(0.12f, 0.2f, 0.3f), new Vector3(0.1f, 0.15f, 0.2f));

        _flat = new BasicEffect(device) { VertexColorEnabled = true, TextureEnabled = false, LightingEnabled = false };
        _lettering = new BasicEffect(device) { VertexColorEnabled = true, TextureEnabled = true, LightingEnabled = false };
    }

    private static void SetLight(DirectionalLight light, Vector3 direction, Vector3 diffuse, Vector3 specular)
    {
        light.Enabled = true;
        light.Direction = Vector3.Normalize(direction);
        light.DiffuseColor = diffuse;
        light.SpecularColor = specular;
    }

    // the same canvas transform the SpriteBatch it sits in uses
    public void Begin(Matrix canvasTransform)
    {
        _canvas = canvasTransform;
        World = Matrix.Identity;
        _plates.Clear();
        _lights.Clear();
        _glows.Clear();
        _letters.Clear();
        _words.Clear();
    }

    public void Flush()
    {
        if (_plates.Count + _lights.Count + _glows.Count + _letters.Count == 0)
            return;

        var oldViewport = _device.Viewport;
        _device.Viewport = new Viewport(CanvasCamera.AreaOf(_canvas));
        _device.RasterizerState = RasterizerState.CullNone;
        // a depth buffer of our own, so plates cover each other properly whatever order they came in
        _device.Clear(ClearOptions.DepthBuffer, Color.Transparent, 1f, 0);

        foreach (var effect in new[] { _lit, _flat, _lettering })
        {
            effect.World = Matrix.Identity;
            effect.View = CanvasCamera.View;
            effect.Projection = CanvasCamera.Projection;
        }

        // the metal
        _device.BlendState = BlendState.AlphaBlend;
        _device.DepthStencilState = DepthStencilState.Default;
        _device.SamplerStates[0] = SamplerState.LinearWrap;
        Draw(_lit, _plates, 0, _plates.Count);

        // what glows in it, sitting on the metal (tested against it, not hiding anything)
        _device.DepthStencilState = DepthStencilState.DepthRead;
        Draw(_flat, _lights, 0, _lights.Count);

        // lettering
        _device.SamplerStates[0] = SamplerState.LinearClamp;
        foreach (var (texture, glow, start, count) in _words)
        {
            _lettering.Texture = texture;
            _device.BlendState = glow ? Add : BlendState.AlphaBlend;
            Draw(_lettering, _letters, start, count);
        }

        // halos last, over everything
        _device.BlendState = Add;
        _device.DepthStencilState = DepthStencilState.None;
        Draw(_flat, _glows, 0, _glows.Count);

        _device.Viewport = oldViewport;
        _plates.Clear();
        _lights.Clear();
        _glows.Clear();
        _letters.Clear();
        _words.Clear();
    }

    private void Draw(BasicEffect effect, List<Vertex> vertices, int start, int count)
    {
        if (count < 3)
            return;
        if (_buffer.Length < count)
            Array.Resize(ref _buffer, Math.Max(count, _buffer.Length * 2));
        vertices.CopyTo(start, _buffer, 0, count);
        foreach (var pass in effect.CurrentTechnique.Passes)
        {
            pass.Apply();
            // in chunks - some graphics cards draw at most 65535 triangles a call
            for (int at = 0; at < count; at += 60000)
            {
                int n = Math.Min(60000, count - at);
                _device.DrawUserPrimitives(PrimitiveType.TriangleList, _buffer, at, n / 3);
            }
        }
    }

    // ---- shapes ------------------------------------------------------------------------------------

    // a solid bevelled plate: its back at z, its face "depth" in front of that, the edge rounded off by "bevel"
    public void Prism(Vector2[] outline, float depth, float bevel, Color colour, float z = 0f)
    {
        int k = outline.Length;
        var normals = EdgeNormals(outline);
        var inner = Inset(outline, normals, bevel);
        float front = z - depth, rim = front + bevel;
        for (int i = 0; i < k; i++)
        {
            var a = outline[i];
            var b = outline[(i + 1) % k];
            var n = normals[i];
            // the side
            Quad(_plates, new Vector3(a, z), new Vector3(b, z), new Vector3(b, rim), new Vector3(a, rim), new Vector3(n, 0f), colour);
            // the bevel, sloping in to the face
            var p0 = new Vector3(a, rim);
            var p1 = new Vector3(b, rim);
            var p2 = new Vector3(inner[(i + 1) % k], front);
            var p3 = new Vector3(inner[i], front);
            Quad(_plates, p0, p1, p2, p3, FaceNormal(p0, p1, p2, new Vector3(n, -1f)), colour);
        }
        for (int i = 1; i < k - 1; i++)
            Triangle(_plates, new Vector3(inner[0], front), new Vector3(inner[i], front), new Vector3(inner[i + 1], front), Forward, colour);
    }

    // A channel sunk into a plate's face (front = the face's z). There's no hole really cut in the plate: it
    // sits a hair in front of the face with its walls lit as if they sloped down into it, which reads the
    // same. Returns the z to put the channel's fills at.
    public float Well(Vector2[] outline, float front, float recess, float wall, Color wallColour, Color floorColour)
    {
        int k = outline.Length;
        var normals = EdgeNormals(outline);
        var inner = Inset(outline, normals, wall);
        float z = front - 0.3f;
        float slope = wall / Math.Max(0.01f, recess);
        for (int i = 0; i < k; i++)
        {
            var n = normals[i];
            var normal = Vector3.Normalize(new Vector3(-n.X, -n.Y, -slope));
            Quad(_plates, new Vector3(outline[i], z), new Vector3(outline[(i + 1) % k], z),
                new Vector3(inner[(i + 1) % k], z), new Vector3(inner[i], z), normal, wallColour);
        }
        for (int i = 1; i < k - 1; i++)
            Triangle(_plates, new Vector3(inner[0], z), new Vector3(inner[i], z), new Vector3(inner[i + 1], z), Forward, floorColour);
        return z - 0.4f;
    }

    // something glowing: one colour
    public void Fill(Vector2[] polygon, float z, Color colour)
    {
        for (int i = 1; i < polygon.Length - 1; i++)
            Triangle(_lights, new Vector3(polygon[0], z), new Vector3(polygon[i], z), new Vector3(polygon[i + 1], z), Forward, colour);
    }

    // something glowing, a colour at each corner of a four-cornered shape (for bars lit like a tube)
    public void Fill(Vector2[] quad, float z, Color c0, Color c1, Color c2, Color c3)
    {
        var p0 = new Vector3(quad[0], z);
        var p1 = new Vector3(quad[1], z);
        var p2 = new Vector3(quad[2], z);
        var p3 = new Vector3(quad[3], z);
        Add3(_lights, p0, Forward, c0);
        Add3(_lights, p1, Forward, c1);
        Add3(_lights, p2, Forward, c2);
        Add3(_lights, p0, Forward, c0);
        Add3(_lights, p2, Forward, c2);
        Add3(_lights, p3, Forward, c3);
    }

    // light spilling out round a shape, fading to nothing "radius" pixels away - added on top of everything
    public void Halo(Vector2[] polygon, float z, float radius, Color colour)
    {
        int k = polygon.Length;
        var normals = EdgeNormals(polygon);
        var none = Color.Transparent;
        for (int i = 0; i < k; i++)
        {
            var a = polygon[i];
            var b = polygon[(i + 1) % k];
            var n = normals[i];
            var next = normals[(i + 1) % k];
            Add3(_glows, new Vector3(a, z), Forward, colour);
            Add3(_glows, new Vector3(b, z), Forward, colour);
            Add3(_glows, new Vector3(b + n * radius, z), Forward, none);
            Add3(_glows, new Vector3(a, z), Forward, colour);
            Add3(_glows, new Vector3(b + n * radius, z), Forward, none);
            Add3(_glows, new Vector3(a + n * radius, z), Forward, none);
            // round the corner into the next edge
            const int steps = 4;
            for (int s = 0; s < steps; s++)
            {
                var d0 = Vector2.Normalize(Vector2.Lerp(n, next, s / (float)steps));
                var d1 = Vector2.Normalize(Vector2.Lerp(n, next, (s + 1) / (float)steps));
                Add3(_glows, new Vector3(b, z), Forward, colour);
                Add3(_glows, new Vector3(b + d0 * radius, z), Forward, none);
                Add3(_glows, new Vector3(b + d1 * radius, z), Forward, none);
            }
        }
    }

    // Lettering laid on a plate at depth z, turned with everything else by World. at = the top of the line,
    // and its left edge, middle or right edge depending on align. glow = added on, for a light halo.
    public void Text(BitmapFont font, string text, Vector2 at, float scale, Color colour, float z, Align align = Align.Left,
        bool glow = false)
    {
        if (text.Length == 0)
            return;
        float width = font.Measure(text, scale).X;
        float x = align switch { Align.Centre => at.X - width / 2f, Align.Right => at.X - width, _ => at.X };
        font.Layout(text, scale, _layout);
        var texture = font.Texture;
        float tw = texture.Width, th = texture.Height;
        int start = _letters.Count;
        foreach (var (source, offset, size) in _layout)
        {
            float l = x + offset.X, t = at.Y + offset.Y;
            var p0 = new Vector3(l, t, z);
            var p1 = new Vector3(l + size.X, t, z);
            var p2 = new Vector3(l + size.X, t + size.Y, z);
            var p3 = new Vector3(l, t + size.Y, z);
            var u0 = new Vector2(source.Left / tw, source.Top / th);
            var u1 = new Vector2(source.Right / tw, source.Top / th);
            var u2 = new Vector2(source.Right / tw, source.Bottom / th);
            var u3 = new Vector2(source.Left / tw, source.Bottom / th);
            Letter(p0, u0, colour);
            Letter(p1, u1, colour);
            Letter(p2, u2, colour);
            Letter(p0, u0, colour);
            Letter(p2, u2, colour);
            Letter(p3, u3, colour);
        }
        int count = _letters.Count - start;
        if (count == 0)
            return;
        // runs in the same font and blend are drawn together
        if (_words.Count > 0 && _words[^1].Texture == texture && _words[^1].Glow == glow
            && _words[^1].Start + _words[^1].Count == start)
        {
            var last = _words[^1];
            _words[^1] = (texture, glow, last.Start, last.Count + count);
        }
        else
            _words.Add((texture, glow, start, count));
    }

    private void Letter(Vector3 position, Vector2 uv, Color colour) =>
        _letters.Add(new Vertex(Vector3.Transform(position, World), Forward, colour, uv));

    // ---- outlines ----------------------------------------------------------------------------------

    // a hexagon: pointy = a point at the top and bottom (flat sides left and right)
    public static Vector2[] Hexagon(Vector2 centre, float radius, bool pointy = true)
    {
        float turn = pointy ? MathHelper.PiOver2 : 0f;
        var points = new Vector2[6];
        for (int i = 0; i < 6; i++)
        {
            float a = turn + i * MathHelper.Pi / 3f;
            points[i] = centre + new Vector2(MathF.Cos(a), MathF.Sin(a)) * radius;
        }
        return points;
    }

    // a box with its corners cut off
    public static Vector2[] Chamfered(float x, float y, float width, float height, float cut)
    {
        cut = Math.Min(cut, Math.Min(width, height) / 2f);
        return new[]
        {
            new Vector2(x + cut, y), new Vector2(x + width - cut, y), new Vector2(x + width, y + cut),
            new Vector2(x + width, y + height - cut), new Vector2(x + width - cut, y + height), new Vector2(x + cut, y + height),
            new Vector2(x, y + height - cut), new Vector2(x, y + cut)
        };
    }

    // ---- the maths ---------------------------------------------------------------------------------

    // each edge's outward direction
    private static Vector2[] EdgeNormals(Vector2[] outline)
    {
        int k = outline.Length;
        var centre = Vector2.Zero;
        foreach (var p in outline)
            centre += p;
        centre /= k;
        var normals = new Vector2[k];
        for (int i = 0; i < k; i++)
        {
            var a = outline[i];
            var b = outline[(i + 1) % k];
            var d = b - a;
            var n = new Vector2(d.Y, -d.X);
            if (n.LengthSquared() > 0f)
                n.Normalize();
            if (Vector2.Dot(n, (a + b) / 2f - centre) < 0f)
                n = -n;
            normals[i] = n;
        }
        return normals;
    }

    // the outline shrunk by "by" all round (each corner moves along its mitre)
    private static Vector2[] Inset(Vector2[] outline, Vector2[] normals, float by)
    {
        int k = outline.Length;
        var inner = new Vector2[k];
        for (int i = 0; i < k; i++)
        {
            var n1 = normals[(i + k - 1) % k];
            var n2 = normals[i];
            float d = 1f + Vector2.Dot(n1, n2);
            var mitre = d > 0.05f ? (n1 + n2) / d : n2;
            inner[i] = outline[i] - mitre * by;
        }
        return inner;
    }

    private static Vector3 FaceNormal(Vector3 a, Vector3 b, Vector3 c, Vector3 toward)
    {
        var n = Vector3.Cross(b - a, c - a);
        if (n.LengthSquared() < 1e-12f)
            return Vector3.Normalize(toward);
        n.Normalize();
        return Vector3.Dot(n, toward) >= 0f ? n : -n;
    }

    private void Quad(List<Vertex> into, Vector3 a, Vector3 b, Vector3 c, Vector3 d, Vector3 normal, Color colour)
    {
        Triangle(into, a, b, c, normal, colour);
        Triangle(into, a, c, d, normal, colour);
    }

    private void Triangle(List<Vertex> into, Vector3 a, Vector3 b, Vector3 c, Vector3 normal, Color colour)
    {
        Add3(into, a, normal, colour);
        Add3(into, b, normal, colour);
        Add3(into, c, normal, colour);
    }

    // one corner, turned by World (the brushed grain stays put on the plate as it turns)
    private void Add3(List<Vertex> into, Vector3 local, Vector3 normal, Color colour)
    {
        var turned = Vector3.TransformNormal(normal, World);
        if (turned.LengthSquared() > 0f)
            turned.Normalize();
        into.Add(new Vertex(Vector3.Transform(local, World), turned, colour, new Vector2(local.X / 256f, local.Y / 256f)));
    }

    // Brushed steel, made rather than loaded: grain dragged sideways, each row a touch lighter or darker
    // than the next. It wraps, so it tiles across a plate of any size.
    private static Texture2D MakeBrushed(GraphicsDevice device)
    {
        const int size = 256, streak = 31;
        var random = new Random(3);
        float Noise() => (float)(random.NextDouble() * 2.0 - 1.0);

        var rows = new float[size];
        for (int y = 0; y < size; y++)
            rows[y] = Noise();
        var grain = new float[size * size];
        for (int i = 0; i < grain.Length; i++)
            grain[i] = Noise();

        var pixels = new Color[size * size];
        for (int y = 0; y < size; y++)
        {
            float band = 0f;
            for (int d = -3; d <= 3; d++)
                band += rows[(y + d + size) % size];
            band /= 7f;
            for (int x = 0; x < size; x++)
            {
                float smear = 0f;
                for (int d = 0; d < streak; d++)
                    smear += grain[y * size + (x + d) % size];
                smear /= streak;
                float v = Math.Clamp(0.9f + 0.23f * band + 0.58f * smear, 0.7f, 1f);
                byte b = (byte)(v * 255f);
                pixels[y * size + x] = new Color(b, b, b, (byte)255);
            }
        }
        var texture = new Texture2D(device, size, size);
        texture.SetData(pixels);
        return texture;
    }

    public void Dispose()
    {
        _lit.Dispose();
        _flat.Dispose();
        _lettering.Dispose();
        _brushed.Dispose();
    }
}
