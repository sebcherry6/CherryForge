using CherryForge.Core.Air;
using CherryForge.Core.Characters;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Draws a fighter outside a fight - the big figures on the character select screen and the
// little ones on the cards. Uses the fighter's portrait image if it has one, otherwise its
// standing animation, playing.
public sealed class FighterPortrait
{
    private readonly SpriteTextureCache _cache;

    public FighterPortrait(SpriteTextureCache cache) => _cache = cache;

    public static SamplerState SamplerFor(Character character) =>
        character.Sprites is ImageSpriteSet ? SamplerState.LinearClamp : SamplerState.PointClamp;

    // feet = where the fighter stands on the canvas; pixelsPerUnit = how big one stage unit is
    // (a fighter is about 85 units tall, so 4.5 makes them about 380 pixels)
    public void Draw(SpriteBatch batch, Character character, int palette, Vector2 feet, float pixelsPerUnit,
        long tick, bool faceLeft, Color tint)
    {
        var frame = FrameAt(character.FindAnimation(0), tick);
        if (frame == null || frame.Group < 0)
            return;

        var sprite = character.Sprites.Find(frame.Group, frame.Number);
        var texture = sprite == null ? null : _cache.Get(sprite, palette);
        if (sprite == null || texture == null)
            return;

        // HD fighters are drawn in their own bigger pixels, so shrink them to stage units first
        float scale = pixelsPerUnit * (character.LocalWidth > 0 ? 320f / character.LocalWidth : 1f);
        bool flip = faceLeft ^ frame.FlipHorizontal;
        var origin = new Vector2(flip ? texture.Width - sprite.AxisX : sprite.AxisX, sprite.AxisY);
        var offset = new Vector2(frame.OffsetX * (faceLeft ? -1 : 1), frame.OffsetY) * scale;

        batch.Draw(texture, feet + offset, null, tint, 0f, origin, scale,
            flip ? SpriteEffects.FlipHorizontally : SpriteEffects.None, 0f);
    }

    // a portrait image, if the fighter's profile names one and it loads
    public Texture2D? PortraitImage(Character character) =>
        character.Profile.Portrait.Length > 0 ? _cache.GetImage(character.Profile.Portrait) : null;

    // which frame of a looping animation is showing at this tick
    private static AirFrame? FrameAt(AirAction? animation, long tick)
    {
        if (animation == null || animation.Frames.Count == 0)
            return null;

        int total = 0;
        foreach (var frame in animation.Frames)
        {
            if (frame.Time < 0)
                break;
            total += Math.Max(1, frame.Time);
        }
        if (total == 0)
            return animation.Frames[0];

        long t = tick % total;
        foreach (var frame in animation.Frames)
        {
            if (frame.Time < 0)
                return frame;
            t -= Math.Max(1, frame.Time);
            if (t < 0)
                return frame;
        }
        return animation.Frames[^1];
    }
}
