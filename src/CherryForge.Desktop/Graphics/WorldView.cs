using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// The fight is drawn into this target, then scaled to the window.
//
// The fight itself works in 426x240 stage units (16:9 at the classic MUGEN height), but the target is
// that times Scale - a whole number picked so the target is half as tall again as the window area (see
// Supersample).
// Classic pixel-art stages and characters are blown up with sharp pixels, while hand-drawn HD fighters
// get drawn at (close to) their real size, so their detail actually reaches the screen.
public sealed class WorldView : IDisposable
{
    public const int Width = 426;
    public const int Height = 240;
    private const int MaxScale = 8;

    // Drawn half as big again as the window needs: the fight's camera leans in (a cinematic goes in past 1.6x)
    // and that keeps the 3D fighters sharp up close, and smooths their edges on the way back down.
    private const float Supersample = 1.5f;

    private readonly GraphicsDevice _device;

    public int Scale { get; private set; }
    public RenderTarget2D Target { get; private set; }

    // every batch drawing into the target uses this, so all the drawing code stays in stage units
    public Matrix Transform => Matrix.CreateScale(Scale);

    public WorldView(GraphicsDevice device)
    {
        _device = device;
        Scale = 3;
        Target = CreateTarget();
    }

    // call before drawing each frame - remakes the target if the window changed size
    public void Fit(Rectangle area)
    {
        int scale = Math.Clamp((int)MathF.Ceiling(area.Height * Supersample / Height), 1, MaxScale);
        if (scale == Scale)
            return;

        Target.Dispose();
        Scale = scale;
        Target = CreateTarget();
    }

    // rounds a stage position to the nearest pixel of the target, so sprites sit on whole pixels
    // without being stuck to the much coarser 320x240 grid
    public float Snap(float value) => MathF.Round(value * Scale) / Scale;

    // sharp pixels when the target is blown up to the window, smooth when it's shrunk down
    public SamplerState SamplerFor(Rectangle area) =>
        area.Height >= Target.Height ? SamplerState.PointClamp : SamplerState.LinearClamp;

    // with a depth buffer, for arenas built in 3D
    private RenderTarget2D CreateTarget() =>
        new(_device, Width * Scale, Height * Scale, false, SurfaceFormat.Color, DepthFormat.Depth24Stencil8, 0, RenderTargetUsage.DiscardContents);

    public void Dispose() => Target.Dispose();
}
