using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// The look laid over the fight once it's on screen: harder contrast, a darker and slightly bloodier
// colour, and film grain crawling over the top. No shaders - it's all blend states:
//   1. the fight is drawn again over itself as "dest + dest * src", which pushes the bright parts up a
//      lot more than the dark ones (contrast)
//   2. a flat colour multiplied over everything sinks it all and leans it towards red
//   3. grain: a few frames of noise, swapped and shifted every couple of ticks
public sealed class FilmGrade : IDisposable
{
    private const int GrainSize = 128;
    private const int GrainFrames = 4;

    // dest + dest * src
    private static readonly BlendState Contrast = new()
    {
        ColorSourceBlend = Blend.DestinationColor,
        ColorDestinationBlend = Blend.One,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    // dest * src
    private static readonly BlendState Multiply = new()
    {
        ColorSourceBlend = Blend.Zero,
        ColorDestinationBlend = Blend.SourceColor,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    private readonly Texture2D _pixel;
    private readonly Texture2D[] _grain = new Texture2D[GrainFrames];
    private readonly Random _random = new(13);

    // how hard each part is pushed - 0 switches it off
    public float ContrastAmount { get; set; } = 0.35f;
    public Color Tint { get; set; } = new(206, 192, 190);
    public float GrainAmount { get; set; } = 0.07f;

    public FilmGrade(GraphicsDevice device)
    {
        _pixel = new Texture2D(device, 1, 1);
        _pixel.SetData(new[] { Color.White });

        // grey noise, a bit clumpy so it reads as grain and not as static
        var noise = new Random(29);
        for (int f = 0; f < GrainFrames; f++)
        {
            var pixels = new Color[GrainSize * GrainSize];
            for (int i = 0; i < pixels.Length; i++)
            {
                int v = noise.Next(256);
                if (noise.Next(9) == 0)
                    v = noise.Next(2) == 0 ? 0 : 255;
                pixels[i] = new Color(v, v, v);
            }
            _grain[f] = new Texture2D(device, GrainSize, GrainSize);
            _grain[f].SetData(pixels);
        }
    }

    // drawFight = how the fight was put on screen (the fight's camera zooms and tilts), so the contrast pass
    // lines up with it; null for a plain stretch over the area
    public void Draw(SpriteBatch batch, Texture2D fight, Rectangle area, SamplerState sampler, long tick, Action<Color>? drawFight = null)
    {
        if (ContrastAmount > 0)
        {
            var amount = new Color(ContrastAmount, ContrastAmount, ContrastAmount);
            batch.Begin(blendState: Contrast, samplerState: sampler);
            if (drawFight != null)
                drawFight(amount);
            else
                batch.Draw(fight, area, amount);
            batch.End();
        }

        batch.Begin(blendState: Multiply);
        batch.Draw(_pixel, area, Tint);
        batch.End();

        if (GrainAmount <= 0)
            return;
        // the grain is drawn at a fixed size in screen pixels, tiled, from a new spot every two ticks
        int frame = (int)(tick / 2 % GrainFrames);
        if (tick % 2 == 0)
            _offset = new Point(_random.Next(GrainSize), _random.Next(GrainSize));
        int scale = Math.Max(1, area.Height / 360);
        var grain = new Rectangle(_offset.X, _offset.Y, area.Width / scale, area.Height / scale);
        batch.Begin(blendState: BlendState.AlphaBlend, samplerState: SamplerState.PointWrap);
        batch.Draw(_grain[frame], area, grain, Color.White * GrainAmount);
        batch.End();
    }

    private Point _offset;

    public void Dispose()
    {
        _pixel.Dispose();
        foreach (var grain in _grain)
            grain.Dispose();
    }
}
