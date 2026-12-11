using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Blood poured over a line of big text: it coats the tops of the letters, runs down them in drips that
// follow the letter shapes, hangs off the bottoms in fat drops, and grows in over a few seconds.
//
// It's worked out once, on the CPU, from the letters themselves: the text is drawn into a render target,
// read back, and every pixel of blood gets a colour (wet red, dark at the edges, a highlight down each
// drip) and an arrival time, packed into the alpha. Drawing it with an alpha test against a rising
// reference then shows only the blood that's got there so far - no shader needed.
public sealed class BloodTitle : IDisposable
{
    private readonly Texture2D _blood;
    private readonly AlphaTestEffect _effect;
    private readonly int _pad;
    private readonly Vector2 _textSize;

    public Vector2 Size { get; }

    // the bottom of every drip (texture pixels) and when it gets there (0..1), for the drops that fall off
    public IReadOnlyList<(Vector2 Tip, float Arrives, float Width)> Drips { get; }

    private static readonly Color Wet = new(150, 8, 16);
    private static readonly Color Rim = new(38, 0, 4);
    private static readonly Color Shine = new(214, 60, 58);

    public BloodTitle(GraphicsDevice device, BitmapFont font, string text, float scale, int seed = 7)
    {
        var textSize = font.Measure(text, scale);
        _textSize = textSize;
        _pad = (int)(textSize.Y * 0.2f);
        int width = (int)textSize.X + _pad * 2;
        int height = (int)(textSize.Y * 2.6f) + _pad;   // room below for the long drips
        Size = new Vector2(width, height);

        var letters = Letters(device, font, text, scale, width, height);
        var (pixels, drips) = Pour(letters, width, height, textSize.Y, seed);
        Drips = drips;

        _blood = new Texture2D(device, width, height);
        _blood.SetData(pixels);
        _effect = new AlphaTestEffect(device)
        {
            VertexColorEnabled = true,
            AlphaFunction = CompareFunction.GreaterEqual
        };
    }

    // where the letters are, as a yes/no per pixel
    private bool[] Letters(GraphicsDevice device, BitmapFont font, string text, float scale, int width, int height)
    {
        var previous = device.GetRenderTargets();
        using var target = new RenderTarget2D(device, width, height);
        using var batch = new SpriteBatch(device);
        device.SetRenderTarget(target);
        device.Clear(Color.Transparent);
        batch.Begin(samplerState: SamplerState.LinearClamp);
        font.Draw(batch, text, new Vector2(_pad, _pad), Color.White, scale);
        batch.End();
        device.SetRenderTargets(previous);

        var data = new Color[width * height];
        target.GetData(data);
        return data.Select(c => c.A > 110).ToArray();
    }

    private static (Color[] Pixels, List<(Vector2, float, float)> Drips) Pour(bool[] letters, int width, int height,
        float textHeight, int seed)
    {
        var rng = new Random(seed);
        var arrive = new float[width * height];       // 0 = no blood here
        bool Inside(int x, int y) => x >= 0 && y >= 0 && x < width && y < height;

        // the top of the letters in every column
        var top = new int[width];
        for (int x = 0; x < width; x++)
        {
            top[x] = -1;
            for (int y = 0; y < height; y++)
                if (letters[y * width + x]) { top[x] = y; break; }
        }

        // a smooth wobble along the text, so the coating's lower edge isn't straight
        float phase1 = rng.NextSingle() * 10, phase2 = rng.NextSingle() * 10;
        float Wobble(int x) => 0.5f + 0.3f * MathF.Sin(x * 0.045f + phase1) + 0.2f * MathF.Sin(x * 0.13f + phase2);

        // 1. the coat poured over the tops of the letters, arriving top first
        var coatEnd = new int[width];
        for (int x = 0; x < width; x++)
        {
            coatEnd[x] = -1;
            if (top[x] < 0)
                continue;
            int depth = (int)(textHeight * (0.12f + 0.2f * Wobble(x)));
            for (int y = top[x]; y < top[x] + depth && y < height; y++)
            {
                if (!letters[y * width + x])
                    break;
                arrive[y * width + x] = 0.02f + 0.28f * (y - top[x]) / (float)depth + 0.05f * Wobble(x * 3);
                coatEnd[x] = y;
            }
        }

        // 2. drips running down from the coat, some just down the letter, some way off the bottom of it
        var drips = new List<(Vector2, float, float)>();
        int count = Math.Max(14, width / 24);
        var used = new List<int>();
        for (int attempt = 0; attempt < count * 6 && drips.Count < count; attempt++)
        {
            int x0 = rng.Next(width);
            if (coatEnd[x0] < 0 || used.Any(u => Math.Abs(u - x0) < 16))
                continue;
            used.Add(x0);

            // a few long runs off the bottom, more that stop on the letter, and little beads along the coat
            float w = textHeight * (0.06f + rng.NextSingle() * 0.07f);
            int start = coatEnd[x0] - 3;
            float kind = rng.NextSingle();
            float length = kind < 0.3f ? textHeight * (0.6f + rng.NextSingle() * 0.9f)
                : kind < 0.7f ? textHeight * (0.15f + rng.NextSingle() * 0.35f)
                : textHeight * (0.04f + rng.NextSingle() * 0.1f);
            float begin = 0.25f + rng.NextSingle() * 0.3f;
            float run = 0.3f + rng.NextSingle() * 0.4f;
            float sway = (rng.NextSingle() - 0.5f) * 0.25f;

            for (int i = 0; i <= (int)length; i++)
            {
                float t = i / length;
                int y = start + i;
                float centre = x0 + MathF.Sin(t * 3f + x0) * sway * 6;
                // it leaves the coat wide and thins as it runs
                float half = w * 0.5f * (1f - 0.35f * t + 0.6f * Math.Max(0f, 1f - t * 6f));
                for (int x = (int)(centre - half - 1); x <= (int)(centre + half + 1); x++)
                {
                    if (!Inside(x, y) || MathF.Abs(x + 0.5f - centre) > half)
                        continue;
                    float when = Math.Min(1f, begin + run * t);
                    int k = y * width + x;
                    if (arrive[k] == 0 || arrive[k] > when)
                        arrive[k] = when;
                }
            }

            // the fat drop hanging off the end
            var tip = new Vector2(x0, start + length);
            float bulb = w * (0.6f + rng.NextSingle() * 0.25f);
            float done = Math.Min(1f, begin + run);
            for (int y = (int)(tip.Y - bulb); y <= (int)(tip.Y + bulb); y++)
                for (int x = (int)(tip.X - bulb); x <= (int)(tip.X + bulb); x++)
                {
                    if (!Inside(x, y))
                        continue;
                    // a teardrop: round at the bottom, narrowing upwards into the drip
                    float dy = (y - tip.Y) / bulb, dx = (x - tip.X) / bulb;
                    float squeeze = dy < 0 ? 1f + dy * 0.45f : 1f;
                    if (dx * dx / (squeeze * squeeze + 0.001f) + dy * dy > 1f)
                        continue;
                    int k = y * width + x;
                    if (arrive[k] == 0 || arrive[k] > done)
                        arrive[k] = done;
                }
            drips.Add((tip + new Vector2(0, bulb), done, bulb));
        }

        // 3. colour: wet red, darker at the edges, a highlight down the left of every run, and a pin of
        //    light on each drop. The alpha holds the arrival time - late blood has a low alpha, so an
        //    alpha test against a falling threshold shows more and more of it.
        bool Blood(int x, int y) => Inside(x, y) && arrive[y * width + x] > 0;
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int k = y * width + x;
                if (arrive[k] <= 0)
                {
                    pixels[k] = new Color(Rim.R, Rim.G, Rim.B, (byte)0);
                    continue;
                }

                int edge = 0;
                for (int r = 1; r <= 3 && edge == 0; r++)
                    if (!Blood(x - r, y) || !Blood(x + r, y) || !Blood(x, y + r) || !Blood(x, y - r))
                        edge = 4 - r;
                var colour = Color.Lerp(Wet, Rim, edge / 3f * 0.8f);
                // light catches the left side of a run of blood, a couple of pixels in from its edge
                if (Blood(x - 3, y) && !Blood(x - 5, y) && Blood(x + 2, y))
                    colour = Color.Lerp(colour, Shine, 0.6f);
                // the coat over the letters is a touch darker than what runs free, with a wet shine along its top
                if (letters[k])
                {
                    colour = Color.Lerp(colour, Rim, 0.15f);
                    if (top[x] >= 0 && y - top[x] is >= 2 and <= 4)
                        colour = Color.Lerp(colour, Shine, 0.7f);
                }

                byte alpha = (byte)Math.Clamp(255 - (int)(arrive[k] * 250), 2, 255);
                colour.A = alpha;
                pixels[k] = colour;
            }
        }
        foreach (var (tipBottom, _, bulb) in drips)
        {
            int sx = (int)(tipBottom.X - bulb * 0.35f), sy = (int)(tipBottom.Y - bulb * 1.2f);
            for (int y = sy; y < sy + 2; y++)
                for (int x = sx; x < sx + 2; x++)
                    if (Blood(x, y))
                    {
                        var p = pixels[y * width + x];
                        pixels[y * width + x] = new Color((byte)255, (byte)190, (byte)180, p.A);
                    }
        }
        return (pixels, drips);
    }

    // centre = where the text's middle is on the canvas (the same point the text is drawn centred on, at the
    // same scale it was made at); grown = 0..1, how far the blood's got
    public void Draw(GraphicsDevice device, SpriteBatch batch, Matrix canvas, Vector2 centre, float grown)
    {
        if (grown <= 0)
            return;
        var viewport = device.Viewport;
        _effect.Projection = Matrix.CreateOrthographicOffCenter(0, viewport.Width, viewport.Height, 0, 0, 1);
        _effect.View = canvas;
        _effect.World = Matrix.Identity;
        _effect.ReferenceAlpha = Math.Clamp(255 - (int)(grown * 250), 1, 255);

        batch.Begin(SpriteSortMode.Deferred, BlendState.Opaque, SamplerState.LinearClamp, DepthStencilState.None,
            RasterizerState.CullNone, _effect);
        batch.Draw(_blood, TopLeft(centre), Color.White);
        batch.End();
    }

    // where the texture's corner goes for text centred on centre (the text sits _pad in from its corner)
    public Vector2 TopLeft(Vector2 centre) => centre - _textSize / 2f - new Vector2(_pad, _pad);

    // a drip's tip on the canvas
    public Vector2 TipOnCanvas(Vector2 tip, Vector2 centre) => TopLeft(centre) + tip;

    public void Dispose()
    {
        _blood.Dispose();
        _effect.Dispose();
    }
}
