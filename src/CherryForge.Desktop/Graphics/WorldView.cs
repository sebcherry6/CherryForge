using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// The fight is drawn at the stage's own resolution (320x240 for classic MUGEN content)
// into this target, then scaled up to the window with sharp pixels.
public sealed class WorldView : IDisposable
{
    public const int Width = 320;
    public const int Height = 240;

    public RenderTarget2D Target { get; }

    public WorldView(GraphicsDevice device) => Target = new RenderTarget2D(device, Width, Height);

    public void Dispose() => Target.Dispose();
}
