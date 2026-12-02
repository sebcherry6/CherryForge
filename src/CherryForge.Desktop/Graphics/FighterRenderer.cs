using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Draws fighters, their shadows and (for debugging) their collision boxes, in stage units.
// HD fighters are drawn shrunk by their Scale, which the world target's own scale-up undoes,
// so a 1280-wide fighter's frames reach the screen at full detail.
public sealed class FighterRenderer
{
    private readonly SpriteTextureCache _cache;
    private readonly WorldView _world;

    public FighterRenderer(SpriteTextureCache cache, WorldView world)
    {
        _cache = cache;
        _world = world;
    }

    // false = draw each frame's clean version instead, where it has one (GameSettings.Gore)
    public bool Gore { get; set; } = true;

    // classic pixel art keeps its sharp pixels, hand-drawn PNG frames get smooth filtering
    public static SamplerState SamplerFor(Fighter fighter) =>
        fighter.Character.Sprites is ImageSpriteSet ? SamplerState.LinearClamp : SamplerState.PointClamp;

    // tint and squash are for Meltdown effects: squash < 1 flattens the fighter down onto their feet
    public void Draw(SpriteBatch batch, Fighter fighter, StageDefinition stage, float cameraX, float cameraY, long tick,
        Color? tint = null, float squash = 1f)
    {
        if (!TryGetSprite(fighter, out var texture, out var origin, out var effects, out var offset))
            return;

        var position = ScreenPosition(fighter, stage, cameraX, cameraY) + offset;

        // shake left and right while frozen by a hit
        if (fighter.IsShaking)
            position.X += (tick & 2) == 0 ? 1 : -1;

        float size = fighter.Scale.ToFloat();
        batch.Draw(texture, position, null, tint ?? TintFor(fighter), 0f, origin, new Vector2(size, size * squash), effects, 0f);
    }

    // the fighter's shape again in one colour - drawn with additive blending it makes a glow
    // (a buffed fighter burning orange, the one who started a super pause lit up)
    public void DrawGlow(SpriteBatch batch, Fighter fighter, StageDefinition stage, float cameraX, float cameraY, Color colour)
    {
        if (!TryGetSprite(fighter, out var texture, out var origin, out var effects, out var offset))
            return;

        var position = ScreenPosition(fighter, stage, cameraX, cameraY) + offset;
        batch.Draw(texture, position, null, colour, 0f, origin, fighter.Scale.ToFloat(), effects, 0f);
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
        float size = fighter.Scale.ToFloat();
        var scale = new Vector2(size, size * Math.Max(0.05f, Math.Abs(stage.ShadowScaleY)));

        batch.Draw(texture, floor, null, Color.Black * strength, 0f, flippedOrigin, scale,
            effects ^ SpriteEffects.FlipVertically, 0f);
    }

    // F1 in a fight: blue = can be hit (Clsn2), red = attack (Clsn1), white cross = position
    public void DrawBoxes(SpriteBatch batch, Primitives primitives, Fighter fighter, StageDefinition stage, float cameraX, float cameraY)
    {
        foreach (var box in fighter.HurtBoxes())
            DrawBox(batch, primitives, box, stage, cameraX, cameraY, new Color(80, 150, 255));

        foreach (var box in fighter.AttackBoxes())
            DrawBox(batch, primitives, box, stage, cameraX, cameraY, fighter.CanHit ? ForgeColours.Molten : Color.Gray);

        var centre = ScreenPosition(fighter, stage, cameraX, cameraY);
        primitives.Rect(batch, centre.X - 3, centre.Y, 7, 1, Color.White);
        primitives.Rect(batch, centre.X, centre.Y - 3, 1, 7, Color.White);
    }

    // a projectile, from its owner's sprites. Drawn normally, then again with additive blending
    // (glow = true) so energy shots light up whatever's behind them.
    public void DrawProjectile(SpriteBatch batch, Projectile projectile, Character owner, StageDefinition stage,
        float cameraX, float cameraY, bool glow = false)
    {
        var frame = projectile.CurrentFrame;
        if (frame == null || owner.Sprites.Find(frame.Group, frame.Number) is not { } sprite
            || _cache.Get(sprite, 1) is not { } texture)
            return;

        bool flipX = (projectile.Facing < 0) ^ frame.FlipHorizontal;
        var origin = new Vector2(flipX ? texture.Width - sprite.AxisX : sprite.AxisX, sprite.AxisY);
        float size = projectile.Scale.ToFloat();
        var position = new Vector2(stage.LocalWidth / 2f + projectile.X.ToFloat() - cameraX,
                                   stage.ZOffset + projectile.Y.ToFloat() - cameraY)
                     + new Vector2(frame.OffsetX * projectile.Facing, frame.OffsetY) * size;

        batch.Draw(texture, position, null, glow ? Color.White * 0.5f : Color.White, 0f, origin, size,
            flipX ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }

    public void DrawProjectileBoxes(SpriteBatch batch, Primitives primitives, Projectile projectile, StageDefinition stage,
        float cameraX, float cameraY)
    {
        foreach (var box in projectile.AttackBoxes())
            DrawBox(batch, primitives, box, stage, cameraX, cameraY, ForgeColours.Molten);
    }

    // PNG fighters have one set of colours, so in a mirror match P2 gets a cherry tint to tell them apart.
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

    private Vector2 ScreenPosition(Fighter fighter, StageDefinition stage, float cameraX, float cameraY) =>
        new(_world.Snap(stage.LocalWidth / 2f + fighter.X.ToFloat() - cameraX), _world.Snap(stage.ZOffset + fighter.Y.ToFloat() - cameraY));

    private bool TryGetSprite(Fighter fighter, out Texture2D texture, out Vector2 origin, out SpriteEffects effects, out Vector2 offset)
    {
        texture = null!;
        origin = Vector2.Zero;
        effects = SpriteEffects.None;
        offset = Vector2.Zero;

        var frame = fighter.CurrentFrame;
        var sprite = frame == null ? null
            : !Gore && frame.CleanSprite >= 0 ? fighter.Character.Sprites.Find(0, frame.CleanSprite)
            : fighter.Character.Sprites.Find(frame.Group, frame.Number);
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
        // offsets are in the fighter's own pixels too
        offset = new Vector2(frame.OffsetX * fighter.Facing, frame.OffsetY) * fighter.Scale.ToFloat();
        return true;
    }
}
