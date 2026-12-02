using CherryForge.Core.Sff;
using CherryForge.Core.Stages;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Draws a MUGEN stage's background elements: normal sprites (with tiling) and parallax floors.
// Animated elements and background controllers aren't supported yet and are skipped.
public sealed class StageRenderer
{
    private static readonly BlendState SubtractBlend = new()
    {
        ColorSourceBlend = Blend.One,
        ColorDestinationBlend = Blend.One,
        ColorBlendFunction = BlendFunction.ReverseSubtract,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One,
        AlphaBlendFunction = BlendFunction.Add
    };

    private readonly SpriteTextureCache _cache;

    public StageRenderer(SpriteTextureCache cache) => _cache = cache;

    // layer 0 is behind the fighters, layer 1 in front. Begins and ends its own batches
    // because some elements need a different blend mode. transform = WorldView.Transform.
    public void DrawLayer(SpriteBatch batch, StageDefinition stage, SffFile sprites, int layer,
        float cameraX, float cameraY, long tick, Matrix transform)
    {
        bool batchOpen = false;
        var currentBlend = BackgroundBlend.None;

        foreach (var element in stage.Elements)
        {
            if (element.Layer != layer || element.Type is not (BackgroundType.Normal or BackgroundType.Parallax))
                continue;

            var sprite = sprites.Find(element.SpriteGroup, element.SpriteNumber);
            if (sprite == null)
                continue;

            var texture = _cache.Get(sprites, sprite, sprites.GetPalette(sprite), colourZeroIsTransparent: element.Mask);
            if (texture == null)
                continue;

            if (!batchOpen || element.Blend != currentBlend)
            {
                if (batchOpen)
                    batch.End();
                batch.Begin(blendState: BlendFor(element.Blend), samplerState: SamplerState.PointClamp, transformMatrix: transform);
                batchOpen = true;
                currentBlend = element.Blend;
            }

            var tint = Color.White * element.Opacity;
            if (element.Type == BackgroundType.Parallax)
                DrawParallax(batch, stage, element, sprite, texture, tint, cameraX, cameraY);
            else
                DrawNormal(batch, stage, element, sprite, texture, tint, cameraX, cameraY, tick);
        }

        if (batchOpen)
            batch.End();
    }

    // the sprite's axis goes at "start", measured from the top centre of the screen,
    // then the whole thing scrolls by camera * delta
    private static void DrawNormal(SpriteBatch batch, StageDefinition stage, BackgroundElement element,
        SffSprite sprite, Texture2D texture, Color tint, float cameraX, float cameraY, long tick)
    {
        float x = stage.LocalWidth / 2f + element.StartX + element.VelocityX * tick - cameraX * element.DeltaX - sprite.AxisX;
        float y = element.StartY + element.VelocityY * tick - cameraY * element.DeltaY - sprite.AxisY;

        foreach (float tileX in TilePositions(x, sprite.Width + element.TileSpacingX, element.TileX, stage.LocalWidth))
        {
            foreach (float tileY in TilePositions(y, sprite.Height + element.TileSpacingY, element.TileY, stage.LocalHeight))
                batch.Draw(texture, new Vector2(MathF.Round(tileX), MathF.Round(tileY)), tint);
        }
    }

    // A parallax floor is drawn one row at a time. Each row scrolls at its own speed, faster towards
    // the bottom (closer to the camera), which gives the floor its perspective.
    private static void DrawParallax(SpriteBatch batch, StageDefinition stage, BackgroundElement element,
        SffSprite sprite, Texture2D texture, Color tint, float cameraX, float cameraY)
    {
        float top = element.StartY - cameraY * element.DeltaY - sprite.AxisY;

        for (int row = 0; row < sprite.Height; row++)
        {
            float t = sprite.Height > 1 ? row / (float)(sprite.Height - 1) : 0f;
            float rowDelta = element.DeltaX * (element.XScaleTop + (element.XScaleBottom - element.XScaleTop) * t);
            float x = stage.LocalWidth / 2f + element.StartX - cameraX * rowDelta - sprite.AxisX;
            var source = new Rectangle(0, row, sprite.Width, 1);

            foreach (float tileX in TilePositions(x, sprite.Width + element.TileSpacingX, element.TileX, stage.LocalWidth))
                batch.Draw(texture, new Vector2(MathF.Round(tileX), MathF.Round(top) + row), source, tint);
        }
    }

    // tile = 0: just once. tile = 1: repeat to fill the screen. tile = n: n copies.
    private static IEnumerable<float> TilePositions(float start, float step, int tile, int screenSize)
    {
        if (tile == 0 || step <= 0)
        {
            yield return start;
            yield break;
        }

        if (tile > 1)
        {
            for (int i = 0; i < tile; i++)
                yield return start + i * step;
            yield break;
        }

        float first = start % step;
        if (first > 0)
            first -= step;

        for (float position = first; position < screenSize; position += step)
            yield return position;
    }

    private static BlendState BlendFor(BackgroundBlend blend) => blend switch
    {
        BackgroundBlend.Add => BlendState.Additive,
        BackgroundBlend.Subtract => SubtractBlend,
        _ => BlendState.AlphaBlend
    };
}
