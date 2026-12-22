using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// The glow round anything bright - eyes and seams, sparks, ki, the arena's lights - bleeding out into the dark
// the way it does through a camera lens. No shaders, the same as the grade: the fight's shrunk down, everything
// under a brightness is taken away (a reverse-subtract blend), what's left is spread out by drawing it over
// itself shifted round in a ring, near and then far, and the fight screen adds that back over the picture.
public sealed class Bloom : IDisposable
{
    // how much smaller than the fight the glow is worked out at - smaller is softer and cheaper
    private const int Shrink = 4;

    // dest - src: takes the threshold off everything, nothing goes below black
    private static readonly BlendState Subtract = new()
    {
        ColorBlendFunction = BlendFunction.ReverseSubtract,
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.One,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    // dest + dest * src: doubles what's left with a white quad
    private static readonly BlendState Boost = new()
    {
        ColorSourceBlend = Blend.DestinationColor,
        ColorDestinationBlend = Blend.One,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    // straight adding, colour as it comes (the tint does the weighting)
    public static readonly BlendState Add = new()
    {
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.One,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    private readonly GraphicsDevice _device;
    private readonly Texture2D _pixel;
    private RenderTarget2D? _a, _b;

    // how bright something has to be to glow (0-1), and how strongly the glow goes back on
    public float Threshold { get; set; } = 0.55f;
    public float Strength { get; set; } = 0.8f;

    // the finished glow, the fight's shape at a quarter of its size; null until the first Prepare
    public Texture2D? Glow => _a;

    public Bloom(GraphicsDevice device)
    {
        _device = device;
        _pixel = new Texture2D(device, 1, 1);
        _pixel.SetData(new[] { Color.White });
    }

    // after the fight's been drawn into its target, before drawing it to the screen (this changes the target)
    public void Prepare(SpriteBatch batch, Texture2D fight)
    {
        if (Strength <= 0f)
            return;
        int width = Math.Max(1, fight.Width / Shrink), height = Math.Max(1, fight.Height / Shrink);
        if (_a == null || _b == null || _a.Width != width || _a.Height != height)
        {
            _a?.Dispose();
            _b?.Dispose();
            _a = new RenderTarget2D(_device, width, height);
            _b = new RenderTarget2D(_device, width, height);
        }
        var all = new Rectangle(0, 0, width, height);

        // shrunk, everything under the threshold taken away, and what's left pushed back up
        _device.SetRenderTarget(_a);
        _device.Clear(Color.Black);
        batch.Begin(blendState: BlendState.Opaque, samplerState: SamplerState.LinearClamp);
        batch.Draw(fight, all, Color.White);
        batch.End();
        batch.Begin(blendState: Subtract);
        batch.Draw(_pixel, all, new Color(Threshold, Threshold, Threshold));
        batch.End();
        batch.Begin(blendState: Boost);
        batch.Draw(_pixel, all, Color.White);
        batch.End();

        // spread out: a tight ring, then a wide one (each pass turned a little so it doesn't come out square)
        Spread(batch, _a, _b, 1.5f, 0f);
        Spread(batch, _b, _a, 4.5f, 0.4f);
    }

    private void Spread(SpriteBatch batch, RenderTarget2D from, RenderTarget2D to, float radius, float twist)
    {
        const int taps = 8;
        _device.SetRenderTarget(to);
        _device.Clear(Color.Black);
        batch.Begin(blendState: Add, samplerState: SamplerState.LinearClamp);
        var share = new Color(1f / taps, 1f / taps, 1f / taps, 1f);
        for (int i = 0; i < taps; i++)
        {
            float angle = twist + i * MathHelper.TwoPi / taps;
            batch.Draw(from, new Vector2(MathF.Cos(angle), MathF.Sin(angle)) * radius, share);
        }
        batch.End();
    }

    public void Dispose()
    {
        _a?.Dispose();
        _b?.Dispose();
        _pixel.Dispose();
    }
}
