using CherryForge.Branding;
using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Draws fighters, their shadows and (for debugging) their collision boxes, in stage pixels.
public sealed class FighterRenderer
{
    private readonly SpriteTextureCache _cache;

    public FighterRenderer(SpriteTextureCache cache) => _cache = cache;

    public void Draw(SpriteBatch batch, Fighter fighter, StageDefinition stage, float cameraX, float cameraY, long tick)
    {
        if (!TryGetSprite(fighter, out var texture, out var origin, out var effects, out var offset))
            return;

        var position = ScreenPosition(fighter, stage, cameraX, cameraY) + offset;

        // shake left and right while frozen by a hit
        if (fighter.IsShaking)
            position.X += (tick & 2) == 0 ? 1 : -1;

        batch.Draw(texture, position, null, TintFor(fighter), 0f, origin, 1f, effects, 0f);
    }

    // a squashed, upside-down dark copy of the sprite on the floor, fading as the fighter goes up
    public void DrawShadow(SpriteBatch batch, Fighter fighter, StageDefinition stage, float cameraX, float cameraY)
    {
        if (!TryGetSprite(fighter, out var texture, out var origin, out var effects, out var offset))
            return;

        float strength = stage.ShadowIntensity / 256f * Math.Clamp(1f + fighter.Y.ToFloat() / 120f, 0.25f, 1f);
        var floor = new Vector2(stage.LocalWidth / 2f + fighter.X.ToFloat() - cameraX + offset.X, stage.ZOffset - cameraY);

        // flipping vertically mirrors the origin too, so the feet stay on the floor line
        var flippedOrigin = new Vector2(origin.X, texture.Height - origin.Y);
        var scale = new Vector2(1f, Math.Max(0.05f, Math.Abs(stage.ShadowScaleY)));

        batch.Draw(texture, floor, null, Color.Black * strength, 0f, flippedOrigin, scale,
            effects ^ SpriteEffects.FlipVertically, 0f);
    }

    // F1 in a fight: blue = can be hit (Clsn2), red = attack (Clsn1), white cross = position
    public void DrawBoxes(SpriteBatch batch, Primitives primitives, Fighter fighter, StageDefinition stage, float cameraX, float cameraY)
    {
        foreach (var box in fighter.HurtBoxes())
            DrawBox(batch, primitives, box, stage, cameraX, cameraY, new Color(80, 150, 255));

        foreach (var box in fighter.AttackBoxes())
            DrawBox(batch, primitives, box, stage, cameraX, cameraY, fighter.CanHit ? BrandColours.PrimaryAccent : Color.Gray);

        var centre = ScreenPosition(fighter, stage, cameraX, cameraY);
        primitives.Rect(batch, centre.X - 3, centre.Y, 7, 1, Color.White);
        primitives.Rect(batch, centre.X, centre.Y - 3, 1, 7, Color.White);
    }

    // PNG fighters have one set of colours, so in a mirror match P2 gets a cherry tint to tell them apart.
    // (MUGEN characters switch palette instead.)
    private static Color TintFor(Fighter fighter) =>
        fighter.PaletteNumber > 1 && fighter.Character.Sprites is ImageSpriteSet ? MirrorTint : Color.White;

    private static readonly Color MirrorTint = new(255, 190, 200);

    private static void DrawBox(SpriteBatch batch, Primitives primitives, BoxF box, StageDefinition stage,
        float cameraX, float cameraY, Color colour)
    {
        float x = stage.LocalWidth / 2f + box.Left.ToFloat() - cameraX;
        float y = stage.ZOffset + box.Top.ToFloat() - cameraY;
        float width = (box.Right - box.Left).ToFloat();
        float height = (box.Bottom - box.Top).ToFloat();

        primitives.Rect(batch, x, y, width, height, colour * 0.25f);
        primitives.Outline(batch, x, y, width, height, colour);
    }

    private static Vector2 ScreenPosition(Fighter fighter, StageDefinition stage, float cameraX, float cameraY) =>
        new(MathF.Round(stage.LocalWidth / 2f + fighter.X.ToFloat() - cameraX), MathF.Round(stage.ZOffset + fighter.Y.ToFloat() - cameraY));

    private bool TryGetSprite(Fighter fighter, out Texture2D texture, out Vector2 origin, out SpriteEffects effects, out Vector2 offset)
    {
        texture = null!;
        origin = Vector2.Zero;
        effects = SpriteEffects.None;
        offset = Vector2.Zero;

        var frame = fighter.CurrentFrame;
        var sprite = frame == null ? null : fighter.Character.Sprites.Find(frame.Group, frame.Number);
        if (frame == null || sprite == null)
            return false;

        var found = _cache.Get(sprite, fighter.PaletteNumber);
        if (found == null)
            return false;

        texture = found;
        bool flipX = (fighter.Facing < 0) ^ frame.FlipHorizontal;

        // SpriteBatch flips the image inside its own rectangle, so a mirrored sprite
        // needs its axis measured from the other side to stay on the same spot
        origin = new Vector2(flipX ? found.Width - sprite.AxisX : sprite.AxisX,
                             frame.FlipVertical ? found.Height - sprite.AxisY : sprite.AxisY);
        effects = (flipX ? SpriteEffects.FlipHorizontally : SpriteEffects.None)
                | (frame.FlipVertical ? SpriteEffects.FlipVertically : SpriteEffects.None);
        offset = new Vector2(frame.OffsetX * fighter.Facing, frame.OffsetY);
        return true;
    }
}
