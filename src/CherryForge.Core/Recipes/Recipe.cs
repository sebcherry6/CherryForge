using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace CherryForge.Core.Recipes;

// An image as a list of steps instead of pixels - the .kkrieger trick. A recipe file is a few hundred bytes
// of JSON; the game runs it once on first launch, caches the PNG and loads that from then on.
//
//   { "size": [256, 256], "seed": 7, "tile": true,
//     "steps": [ { "op": "fill", "colour": [40, 40, 46] },
//                { "op": "noise", "scale": 8, "octaves": 4, "from": [0, 0, 0], "to": [255, 255, 255], "blend": "multiply" } ] }
//
// Each step either paints a layer and blends it onto the image (fill, gradient, noise, cells, rect, ellipse,
// lines, bricks) or changes the image itself (blur, glow, warp, levels, bevel, vignette). See docs/recipe-format.md.
// Everything is worked out from the seed with integer hashing, so a recipe gives the same pixels on every machine.
public sealed class Recipe
{
    // .recipe.json files - bump Version when an op changes, so cached images get made again
    public const string Extension = ".recipe.json";
    public const int Version = 1;
    public const int MaxSize = 2048;

    public int Width { get; }
    public int Height { get; }
    public uint Seed { get; }
    // noise, blur and warp wrap round the edges, so the image repeats without a seam (for textures)
    public bool Tile { get; }
    public IReadOnlyList<JsonElement> Steps { get; }

    private readonly string _source;

    private Recipe(int width, int height, uint seed, bool tile, IReadOnlyList<JsonElement> steps, string source)
    {
        Width = width;
        Height = height;
        Seed = seed;
        Tile = tile;
        Steps = steps;
        _source = source;
    }

    public static Recipe Load(string path) => Parse(File.ReadAllText(path));

    public static Recipe Parse(string json)
    {
        using var document = JsonDocument.Parse(json, new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        var root = document.RootElement;
        int width = 256, height = 256;
        if (root.TryGetProperty("size", out var size))
        {
            width = size[0].GetInt32();
            height = size[1].GetInt32();
        }
        if (width < 1 || height < 1 || width > MaxSize || height > MaxSize)
            throw new InvalidDataException($"A recipe image has to be between 1x1 and {MaxSize}x{MaxSize}, not {width}x{height}.");

        uint seed = root.TryGetProperty("seed", out var s) ? (uint)s.GetInt64() : 1;
        bool tile = root.TryGetProperty("tile", out var t) && t.ValueKind == JsonValueKind.True;
        var steps = root.TryGetProperty("steps", out var list)
            ? list.EnumerateArray().Select(step => step.Clone()).ToList()
            : new List<JsonElement>();
        foreach (var step in steps)
        {
            var op = Text(step, "op", "");
            if (!Ops.Contains(op))
                throw new InvalidDataException($"Unknown recipe step \"{op}\" - it can be {string.Join(", ", Ops)}.");
        }
        return new Recipe(width, height, seed, tile, steps, json);
    }

    public static readonly string[] Ops =
    {
        "fill", "gradient", "noise", "cells", "rect", "ellipse", "lines", "bricks",
        "blur", "glow", "warp", "levels", "bevel", "vignette"
    };

    // changes whenever the recipe or the ops change - the cache keys on it
    public string Hash
    {
        get
        {
            var bytes = SHA256.HashData(Encoding.UTF8.GetBytes($"v{Version}\n{_source.Replace("\r\n", "\n")}"));
            return Convert.ToHexString(bytes, 0, 6).ToLowerInvariant();
        }
    }

    public RecipeImage Render()
    {
        var image = new RecipeImage(Width, Height);
        int index = 0;
        foreach (var step in Steps)
        {
            Apply(image, step, Seed + (uint)index * 7919u);
            index++;
        }
        return image;
    }

    // ---- the steps ---------------------------------------------------------------------------------

    private void Apply(RecipeImage image, JsonElement step, uint seed)
    {
        var op = Text(step, "op", "");
        switch (op)
        {
            case "blur": Blur(image, Math.Max(1, (int)Number(step, "radius", 2)), Tile); return;
            case "glow": Glow(image, step); return;
            case "warp": Warp(image, step, seed); return;
            case "levels": Levels(image, step); return;
            case "bevel": Bevel(image, step); return;
            case "vignette": Vignette(image, step); return;
        }

        var layer = new RecipeImage(Width, Height);
        switch (op)
        {
            case "fill": Fill(layer, Colour(step, "colour", new[] { 0f, 0, 0, 1 })); break;
            case "gradient": Gradient(layer, step); break;
            case "noise": Noise(layer, step, seed); break;
            case "cells": Cells(layer, step, seed); break;
            case "rect": Shapes(layer, step, ellipse: false); break;
            case "ellipse": Shapes(layer, step, ellipse: true); break;
            case "lines": Lines(layer, step); break;
            case "bricks": Bricks(layer, step); break;
        }
        Blend(image, layer, Text(step, "blend", "normal"), Math.Clamp(Number(step, "opacity", 1), 0, 1));
    }

    private static void Fill(RecipeImage layer, float[] c)
    {
        for (int i = 0; i < layer.Width * layer.Height; i++)
            layer.Set(i, c[0], c[1], c[2], c[3]);
    }

    // "direction": "vertical" (top to bottom), "horizontal" (left to right) or "radial" (centre outwards)
    private void Gradient(RecipeImage layer, JsonElement step)
    {
        var from = Colour(step, "from", new[] { 0f, 0, 0, 1 });
        var to = Colour(step, "to", new[] { 1f, 1, 1, 1 });
        var direction = Text(step, "direction", "vertical");
        var centre = Floats(step, "centre", 0.5f, 0.5f);
        float radius = Number(step, "radius", 0.7f);

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                float u = (x + 0.5f) / Width, v = (y + 0.5f) / Height;
                float t = direction switch
                {
                    "horizontal" => u,
                    "radial" => MathF.Sqrt((u - centre[0]) * (u - centre[0]) + (v - centre[1]) * (v - centre[1])) / Math.Max(0.001f, radius),
                    _ => v
                };
                Mix(layer, y * Width + x, from, to, Math.Clamp(t, 0, 1));
            }
        }
    }

    // value noise in octaves: "scale" = how many blobs across, "octaves" = how much finer detail on top
    private void Noise(RecipeImage layer, JsonElement step, uint seed)
    {
        var from = Colour(step, "from", new[] { 0f, 0, 0, 1 });
        var to = Colour(step, "to", new[] { 1f, 1, 1, 1 });
        float scale = Math.Max(1, Number(step, "scale", 8));
        int octaves = Math.Clamp((int)Number(step, "octaves", 4), 1, 8);
        float contrast = Number(step, "contrast", 1);
        var stretch = Floats(step, "stretch", 1, 1);

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                float n = Fbm(x / (float)Width * scale * stretch[0], y / (float)Height * scale * stretch[1], (int)(scale * stretch[0]),
                    (int)(scale * stretch[1]), octaves, seed);
                n = Math.Clamp((n - 0.5f) * contrast + 0.5f, 0, 1);
                Mix(layer, y * Width + x, from, to, n);
            }
        }
    }

    // Worley cells: "edge" colour along the cracks between cells, "from"/"to" across each cell
    private void Cells(RecipeImage layer, JsonElement step, uint seed)
    {
        var from = Colour(step, "from", new[] { 0f, 0, 0, 1 });
        var to = Colour(step, "to", new[] { 0f, 0, 0, 1 });
        var edgeColour = Colour(step, "edge", new[] { 1f, 1, 1, 1 });
        int count = Math.Max(1, (int)Number(step, "scale", 6));
        float width = Number(step, "width", 0.06f);

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                float px = x / (float)Width * count, py = y / (float)Height * count;
                int cx = (int)MathF.Floor(px), cy = (int)MathF.Floor(py);
                float first = float.MaxValue, second = float.MaxValue;
                uint nearest = 0;
                for (int oy = -1; oy <= 1; oy++)
                {
                    for (int ox = -1; ox <= 1; ox++)
                    {
                        int gx = cx + ox, gy = cy + oy;
                        int hx = Tile ? Wrap(gx, count) : gx, hy = Tile ? Wrap(gy, count) : gy;
                        uint h = HashCell(hx, hy, seed);
                        float fx = gx + Unit(h), fy = gy + Unit(h * 747796405u + 2891336453u);
                        float d = MathF.Sqrt((fx - px) * (fx - px) + (fy - py) * (fy - py));
                        if (d < first)
                        {
                            second = first;
                            first = d;
                            nearest = h;
                        }
                        else if (d < second)
                        {
                            second = d;
                        }
                    }
                }
                int i = y * Width + x;
                Mix(layer, i, from, to, Unit(nearest * 2654435761u));
                float edge = Math.Clamp(1 - (second - first) / Math.Max(0.0001f, width), 0, 1);
                if (edge > 0)
                    BlendPixel(layer, i, edgeColour, edge);
            }
        }
    }

    // "area": [x, y, w, h] in pixels; "repeat": [stepX, stepY] stamps it across the whole image
    private void Shapes(RecipeImage layer, JsonElement step, bool ellipse)
    {
        var colour = Colour(step, "colour", new[] { 1f, 1, 1, 1 });
        var area = Floats(step, "area", 0, 0, Width, Height);
        var repeat = Floats(step, "repeat", 0, 0);
        float stepX = repeat[0] > 0 ? repeat[0] : Width * 4f, stepY = repeat[1] > 0 ? repeat[1] : Height * 4f;

        for (float oy = 0; oy < Height; oy += stepY)
        {
            for (float ox = 0; ox < Width; ox += stepX)
            {
                float left = area[0] + ox, top = area[1] + oy, w = area[2], h = area[3];
                for (int y = (int)MathF.Floor(top); y < (int)MathF.Ceiling(top + h); y++)
                {
                    for (int x = (int)MathF.Floor(left); x < (int)MathF.Ceiling(left + w); x++)
                    {
                        int px = Tile ? Wrap(x, Width) : x, py = Tile ? Wrap(y, Height) : y;
                        if (px < 0 || py < 0 || px >= Width || py >= Height)
                            continue;
                        float cover = 1;
                        if (ellipse)
                        {
                            float dx = (x + 0.5f - (left + w / 2)) / (w / 2), dy = (y + 0.5f - (top + h / 2)) / (h / 2);
                            float d = MathF.Sqrt(dx * dx + dy * dy);
                            // a pixel's worth of soft edge
                            cover = Math.Clamp((1 - d) * Math.Min(w, h) / 2 + 0.5f, 0, 1);
                        }
                        if (cover > 0)
                            BlendPixel(layer, py * Width + px, colour, cover);
                    }
                }
            }
        }
    }

    // straight lines every "spacing" pixels, "width" thick - seams, panel joins, grating
    private void Lines(RecipeImage layer, JsonElement step)
    {
        var colour = Colour(step, "colour", new[] { 0f, 0, 0, 1 });
        float spacing = Math.Max(1, Number(step, "spacing", 32));
        float width = Math.Max(0.5f, Number(step, "width", 2));
        float offset = Number(step, "offset", 0);
        bool vertical = Text(step, "direction", "horizontal") == "vertical";

        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                float along = (vertical ? x : y) - offset;
                float d = along - MathF.Floor(along / spacing) * spacing;
                if (d < width)
                    BlendPixel(layer, y * Width + x, colour, 1);
            }
        }
    }

    // mortar lines in a brick pattern, every other row shifted half a brick
    private void Bricks(RecipeImage layer, JsonElement step)
    {
        var colour = Colour(step, "colour", new[] { 0f, 0, 0, 1 });
        var size = Floats(step, "size", 64, 32);
        float mortar = Math.Max(0.5f, Number(step, "mortar", 3));

        for (int y = 0; y < Height; y++)
        {
            int row = (int)MathF.Floor(y / size[1]);
            float shift = row % 2 == 0 ? 0 : size[0] / 2;
            for (int x = 0; x < Width; x++)
            {
                float bx = x + shift - MathF.Floor((x + shift) / size[0]) * size[0];
                float by = y - row * size[1];
                if (bx < mortar || by < mortar)
                    BlendPixel(layer, y * Width + x, colour, 1);
            }
        }
    }

    // "blend": normal, add, multiply or screen; "opacity" 0-1
    private static void Blend(RecipeImage image, RecipeImage layer, string mode, float opacity)
    {
        var dst = image.Pixels;
        var src = layer.Pixels;
        for (int i = 0; i < dst.Length; i += 4)
        {
            float a = src[i + 3] * opacity;
            if (a <= 0)
                continue;
            for (int c = 0; c < 3; c++)
            {
                float d = dst[i + c], s = src[i + c];
                float mixed = mode switch
                {
                    "add" => d + s,
                    "multiply" => d * s,
                    "screen" => 1 - (1 - d) * (1 - s),
                    _ => s
                };
                dst[i + c] = Math.Clamp(d + (mixed - d) * a, 0, 1);
            }
            if (mode == "normal")
                dst[i + 3] = a + dst[i + 3] * (1 - a);
        }
    }

    // ---- steps that change the image ---------------------------------------------------------------

    private static void Blur(RecipeImage image, int radius, bool wrap)
    {
        // two box blurs each way is close enough to a soft gaussian
        for (int pass = 0; pass < 2; pass++)
        {
            BoxBlur(image, radius, horizontal: true, wrap);
            BoxBlur(image, radius, horizontal: false, wrap);
        }
    }

    private static void BoxBlur(RecipeImage image, int radius, bool horizontal, bool wrap)
    {
        int w = image.Width, h = image.Height;
        var source = (float[])image.Pixels.Clone();
        int lines = horizontal ? h : w, length = horizontal ? w : h;
        for (int line = 0; line < lines; line++)
        {
            for (int k = 0; k < length; k++)
            {
                float r = 0, g = 0, b = 0, a = 0;
                int count = 0;
                for (int o = -radius; o <= radius; o++)
                {
                    int p = k + o;
                    if (wrap)
                        p = Wrap(p, length);
                    else if (p < 0 || p >= length)
                        continue;
                    int i = (horizontal ? line * w + p : p * w + line) * 4;
                    r += source[i];
                    g += source[i + 1];
                    b += source[i + 2];
                    a += source[i + 3];
                    count++;
                }
                int j = (horizontal ? line * w + k : k * w + line) * 4;
                image.Pixels[j] = r / count;
                image.Pixels[j + 1] = g / count;
                image.Pixels[j + 2] = b / count;
                image.Pixels[j + 3] = a / count;
            }
        }
    }

    // the bright parts, blurred and added back on top - molten metal, lit windows
    private void Glow(RecipeImage image, JsonElement step)
    {
        float threshold = Number(step, "threshold", 0.6f);
        float amount = Number(step, "amount", 1);
        var bright = new RecipeImage(Width, Height);
        for (int i = 0; i < image.Pixels.Length; i += 4)
        {
            float l = Luminance(image.Pixels, i);
            float k = Math.Clamp((l - threshold) / Math.Max(0.001f, 1 - threshold), 0, 1);
            bright.Pixels[i] = image.Pixels[i] * k;
            bright.Pixels[i + 1] = image.Pixels[i + 1] * k;
            bright.Pixels[i + 2] = image.Pixels[i + 2] * k;
            bright.Pixels[i + 3] = 1;
        }
        Blur(bright, Math.Max(1, (int)Number(step, "radius", 6)), Tile);
        for (int i = 0; i < image.Pixels.Length; i += 4)
            for (int c = 0; c < 3; c++)
                image.Pixels[i + c] = Math.Clamp(image.Pixels[i + c] + bright.Pixels[i + c] * amount, 0, 1);
    }

    // pushes every pixel around by a noise field - wobbly cracks, molten swirls
    private void Warp(RecipeImage image, JsonElement step, uint seed)
    {
        float scale = Math.Max(1, Number(step, "scale", 4));
        float amount = Number(step, "amount", 8);
        var source = (float[])image.Pixels.Clone();
        int period = (int)scale;
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                float u = x / (float)Width * scale, v = y / (float)Height * scale;
                float dx = (Fbm(u, v, period, period, 3, seed) - 0.5f) * 2 * amount;
                float dy = (Fbm(u, v, period, period, 3, seed ^ 0x9E3779B9u) - 0.5f) * 2 * amount;
                Sample(source, Width, Height, x + dx, y + dy, Tile, image.Pixels, (y * Width + x) * 4);
            }
        }
    }

    // "multiply": [r, g, b] (1 = no change), "add": [r, g, b] (0-255), "contrast": 1 = no change
    private static void Levels(RecipeImage image, JsonElement step)
    {
        var multiply = Floats(step, "multiply", 1, 1, 1);
        var add = Floats(step, "add", 0, 0, 0);
        float contrast = Number(step, "contrast", 1);
        for (int i = 0; i < image.Pixels.Length; i += 4)
            for (int c = 0; c < 3; c++)
                image.Pixels[i + c] = Math.Clamp(((image.Pixels[i + c] * multiply[c] + add[c] / 255f) - 0.5f) * contrast + 0.5f, 0, 1);
    }

    // lights the image as if its brightness were height: raised edges catch the light from the top left
    private void Bevel(RecipeImage image, JsonElement step)
    {
        float amount = Number(step, "amount", 0.6f);
        var source = (float[])image.Pixels.Clone();
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                float here = Luminance(source, Index(x, y));
                float upLeft = Luminance(source, Index(x - 1, y - 1));
                float shade = (here - upLeft) * amount;
                int i = (y * Width + x) * 4;
                for (int c = 0; c < 3; c++)
                    image.Pixels[i + c] = Math.Clamp(image.Pixels[i + c] + shade, 0, 1);
            }
        }

        int Index(int x, int y)
        {
            if (Tile)
            {
                x = Wrap(x, Width);
                y = Wrap(y, Height);
            }
            else
            {
                x = Math.Clamp(x, 0, Width - 1);
                y = Math.Clamp(y, 0, Height - 1);
            }
            return (y * Width + x) * 4;
        }
    }

    private void Vignette(RecipeImage image, JsonElement step)
    {
        float amount = Number(step, "amount", 0.6f);
        var colour = Colour(step, "colour", new[] { 0f, 0, 0, 1 });
        for (int y = 0; y < Height; y++)
        {
            for (int x = 0; x < Width; x++)
            {
                float u = (x + 0.5f) / Width * 2 - 1, v = (y + 0.5f) / Height * 2 - 1;
                float d = Math.Clamp((MathF.Sqrt(u * u + v * v) - 0.5f) / 0.9f, 0, 1);
                BlendPixel(image, y * Width + x, colour, d * d * amount);
            }
        }
    }

    // ---- noise -------------------------------------------------------------------------------------

    // fractal value noise in 0-1. periodX/periodY > 0 make it repeat (every period cells at the first octave)
    private float Fbm(float x, float y, int periodX, int periodY, int octaves, uint seed)
    {
        float total = 0, amplitude = 0.5f, weight = 0;
        int px = Math.Max(1, periodX), py = Math.Max(1, periodY);
        for (int o = 0; o < octaves; o++)
        {
            total += ValueNoise(x, y, Tile ? px : 0, Tile ? py : 0, seed + (uint)o * 1013u) * amplitude;
            weight += amplitude;
            x *= 2;
            y *= 2;
            px *= 2;
            py *= 2;
            amplitude *= 0.5f;
        }
        return total / weight;
    }

    private static float ValueNoise(float x, float y, int periodX, int periodY, uint seed)
    {
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        float fx = x - x0, fy = y - y0;
        float sx = fx * fx * (3 - 2 * fx), sy = fy * fy * (3 - 2 * fy);

        float Corner(int cx, int cy)
        {
            if (periodX > 0)
                cx = Wrap(cx, periodX);
            if (periodY > 0)
                cy = Wrap(cy, periodY);
            return Unit(HashCell(cx, cy, seed));
        }

        float a = Corner(x0, y0), b = Corner(x0 + 1, y0), c = Corner(x0, y0 + 1), d = Corner(x0 + 1, y0 + 1);
        return (a + (b - a) * sx) + ((c + (d - c) * sx) - (a + (b - a) * sx)) * sy;
    }

    private static uint HashCell(int x, int y, uint seed)
    {
        unchecked
        {
            uint h = (uint)x * 374761393u + (uint)y * 668265263u + seed * 2246822519u;
            h = (h ^ (h >> 13)) * 1274126177u;
            return h ^ (h >> 16);
        }
    }

    private static float Unit(uint h) => (h & 0xFFFFFF) / 16777216f;

    private static int Wrap(int value, int period) => ((value % period) + period) % period;

    // ---- small helpers -----------------------------------------------------------------------------

    private static float Luminance(float[] p, int i) => p[i] * 0.299f + p[i + 1] * 0.587f + p[i + 2] * 0.114f;

    private static void Mix(RecipeImage layer, int i, float[] a, float[] b, float t) =>
        layer.Set(i, a[0] + (b[0] - a[0]) * t, a[1] + (b[1] - a[1]) * t, a[2] + (b[2] - a[2]) * t, a[3] + (b[3] - a[3]) * t);

    // paints a colour over one pixel by "amount" (with the colour's own alpha)
    private static void BlendPixel(RecipeImage image, int i, float[] colour, float amount)
    {
        float a = Math.Clamp(colour[3] * amount, 0, 1);
        var p = image.Pixels;
        int j = i * 4;
        p[j] += (colour[0] - p[j]) * a;
        p[j + 1] += (colour[1] - p[j + 1]) * a;
        p[j + 2] += (colour[2] - p[j + 2]) * a;
        p[j + 3] = a + p[j + 3] * (1 - a);
    }

    private static void Sample(float[] source, int w, int h, float x, float y, bool wrap, float[] target, int at)
    {
        int x0 = (int)MathF.Floor(x), y0 = (int)MathF.Floor(y);
        float fx = x - x0, fy = y - y0;
        for (int c = 0; c < 4; c++)
        {
            float Get(int px, int py)
            {
                px = wrap ? Wrap(px, w) : Math.Clamp(px, 0, w - 1);
                py = wrap ? Wrap(py, h) : Math.Clamp(py, 0, h - 1);
                return source[(py * w + px) * 4 + c];
            }
            float top = Get(x0, y0) + (Get(x0 + 1, y0) - Get(x0, y0)) * fx;
            float bottom = Get(x0, y0 + 1) + (Get(x0 + 1, y0 + 1) - Get(x0, y0 + 1)) * fx;
            target[at + c] = top + (bottom - top) * fy;
        }
    }

    private static string Text(JsonElement e, string name, string fallback) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? fallback : fallback;

    private static float Number(JsonElement e, string name, float fallback) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetSingle() : fallback;

    private static float[] Floats(JsonElement e, string name, params float[] fallback)
    {
        var result = (float[])fallback.Clone();
        if (e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array)
        {
            int i = 0;
            foreach (var item in v.EnumerateArray())
            {
                if (i >= result.Length)
                    break;
                result[i++] = item.GetSingle();
            }
        }
        return result;
    }

    // [r, g, b] or [r, g, b, a], 0-255 -> 0-1
    private static float[] Colour(JsonElement e, string name, float[] fallback)
    {
        if (!e.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.Array)
            return fallback;
        var c = v.EnumerateArray().Select(x => x.GetSingle() / 255f).ToList();
        while (c.Count < 4)
            c.Add(1);
        return c.Take(4).ToArray();
    }
}

// The image a recipe makes: straight (not premultiplied) RGBA, 0-1 floats.
public sealed class RecipeImage
{
    public int Width { get; }
    public int Height { get; }
    public float[] Pixels { get; }

    public RecipeImage(int width, int height)
    {
        Width = width;
        Height = height;
        Pixels = new float[width * height * 4];
    }

    public void Set(int index, float r, float g, float b, float a)
    {
        int i = index * 4;
        Pixels[i] = r;
        Pixels[i + 1] = g;
        Pixels[i + 2] = b;
        Pixels[i + 3] = a;
    }

    public byte[] ToRgba()
    {
        var bytes = new byte[Pixels.Length];
        for (int i = 0; i < Pixels.Length; i++)
            bytes[i] = (byte)Math.Clamp((int)MathF.Round(Pixels[i] * 255), 0, 255);
        return bytes;
    }
}
