using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Plain shapes for the HUD, menus, sparks and debug boxes - all drawn with a couple of tiny textures.
public sealed class Primitives : IDisposable
{
    public Texture2D Pixel { get; }

    // white dot that fades out towards the edge, for glows and sparks
    public Texture2D SoftCircle { get; }

    // solid anti-aliased dot
    public Texture2D Circle { get; }

    // for effects: a soft ring (shockwaves), a streak that tapers at both ends (sparks, speed lines),
    // a flame tongue (auras), a band of streaky energy that tiles left to right (beams), and a vignette
    // that's clear in the middle and dark at the edges
    public Texture2D Ring { get; }
    public Texture2D Streak { get; }
    public Texture2D Flame { get; }
    public Texture2D Energy { get; }
    public Texture2D Vignette { get; }

    public Primitives(GraphicsDevice device)
    {
        Pixel = new Texture2D(device, 1, 1);
        Pixel.SetData(new[] { Color.White });

        SoftCircle = MakeCircle(device, 64, soft: true);
        Circle = MakeCircle(device, 32, soft: false);
        Ring = Make(device, 64, 64, (u, v) =>
        {
            float d = new Vector2(u - 0.5f, v - 0.5f).Length() * 2f;
            return MathF.Pow(Math.Clamp(1f - MathF.Abs(d - 0.85f) / 0.15f, 0f, 1f), 1.5f);
        });
        Streak = Make(device, 64, 16, (u, v) =>
            MathF.Pow(MathF.Sin(u * MathF.PI), 0.8f) * MathF.Pow(Math.Clamp(1f - MathF.Abs(v - 0.5f) * 2f, 0f, 1f), 1.6f));
        Flame = Make(device, 32, 64, (u, v) =>
        {
            // a teardrop: wide and round at the bottom, licking to a point at the top
            float width = 0.5f * MathF.Pow(v, 0.7f);
            float across = MathF.Abs(u - 0.5f) / Math.Max(0.02f, width);
            float along = v < 0.85f ? 1f : (1f - v) / 0.15f;
            return MathF.Pow(Math.Clamp(1f - across, 0f, 1f), 1.4f) * along * MathF.Pow(v, 0.4f);
        });
        var noise = new Random(17);
        var streaks = Enumerable.Range(0, 14).Select(_ => (Y: noise.NextSingle(), Phase: noise.NextSingle() * MathF.Tau,
            Waves: 1 + noise.Next(4), Strength: 0.2f + noise.NextSingle() * 0.5f)).ToArray();
        Energy = Make(device, 128, 32, (u, v) =>
        {
            // bright through the middle, soft at the edges, with streaks running along it that wrap round
            float edge = MathF.Pow(Math.Clamp(1f - MathF.Abs(v - 0.5f) * 2f, 0f, 1f), 1.2f);
            float lines = 0f;
            foreach (var s in streaks)
            {
                float y = s.Y + 0.12f * MathF.Sin(u * MathF.Tau * s.Waves + s.Phase);
                lines += s.Strength * MathF.Max(0f, 1f - MathF.Abs(v - y) * 14f);
            }
            return Math.Clamp(edge * (0.55f + lines), 0f, 1f);
        });
        Vignette = Make(device, 128, 128, (u, v) =>
        {
            float d = new Vector2(u - 0.5f, v - 0.5f).Length() * 2f;
            return MathF.Pow(Math.Clamp((d - 0.45f) / 0.75f, 0f, 1f), 1.6f);
        });
    }

    // a white texture whose alpha comes from shape(u, v), both 0..1 (premultiplied, like the rest)
    private static Texture2D Make(GraphicsDevice device, int width, int height, Func<float, float, float> shape)
    {
        var pixels = new Color[width * height];
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                pixels[y * width + x] = Color.White * Math.Clamp(shape((x + 0.5f) / width, (y + 0.5f) / height), 0f, 1f);
        var texture = new Texture2D(device, width, height);
        texture.SetData(pixels);
        return texture;
    }

    // a tapered streak from one point to another
    public void StreakLine(SpriteBatch batch, Vector2 from, Vector2 to, Color colour, float width)
    {
        var delta = to - from;
        float length = delta.Length();
        if (length < 0.01f)
            return;
        batch.Draw(Streak, from, null, colour, MathF.Atan2(delta.Y, delta.X), new Vector2(0f, Streak.Height / 2f),
            new Vector2(length / Streak.Width, width / Streak.Height), SpriteEffects.None, 0f);
    }

    // a ring round a point, squashed by flatten (1 = round, 0.2 = an ellipse lying on the floor)
    public void RingAt(SpriteBatch batch, Vector2 centre, float radius, Color colour, float flatten = 1f)
    {
        float scale = radius * 2f / Ring.Width;
        batch.Draw(Ring, centre, null, colour, 0f, new Vector2(Ring.Width / 2f), new Vector2(scale, scale * flatten), SpriteEffects.None, 0f);
    }

    // a flame tongue standing on its base, leaning by angle (radians, 0 = straight up)
    public void FlameAt(SpriteBatch batch, Vector2 basePoint, float width, float height, float angle, Color colour)
    {
        batch.Draw(Flame, basePoint, null, colour, angle, new Vector2(Flame.Width / 2f, Flame.Height),
            new Vector2(width / Flame.Width, height / Flame.Height), SpriteEffects.None, 0f);
    }

    public void Rect(SpriteBatch batch, float x, float y, float width, float height, Color colour) =>
        batch.Draw(Pixel, new Vector2(x, y), null, colour, 0f, Vector2.Zero, new Vector2(width, height), SpriteEffects.None, 0f);

    public void Outline(SpriteBatch batch, float x, float y, float width, float height, Color colour, float thickness = 1f)
    {
        Rect(batch, x, y, width, thickness, colour);
        Rect(batch, x, y + height - thickness, width, thickness, colour);
        Rect(batch, x, y, thickness, height, colour);
        Rect(batch, x + width - thickness, y, thickness, height, colour);
    }

    public void Line(SpriteBatch batch, Vector2 from, Vector2 to, Color colour, float thickness = 1f)
    {
        var delta = to - from;
        batch.Draw(Pixel, from, null, colour, MathF.Atan2(delta.Y, delta.X), new Vector2(0f, 0.5f),
            new Vector2(delta.Length(), thickness), SpriteEffects.None, 0f);
    }

    public void Dot(SpriteBatch batch, Vector2 centre, float radius, Color colour, bool soft = false)
    {
        var texture = soft ? SoftCircle : Circle;
        float scale = radius * 2f / texture.Width;
        batch.Draw(texture, centre, null, colour, 0f, new Vector2(texture.Width / 2f), scale, SpriteEffects.None, 0f);
    }

    public void Dispose()
    {
        Pixel.Dispose();
        SoftCircle.Dispose();
        Circle.Dispose();
        Ring.Dispose();
        Streak.Dispose();
        Flame.Dispose();
        Energy.Dispose();
        Vignette.Dispose();
    }

    // colours are premultiplied, which is what SpriteBatch's default blend expects
    private static Texture2D MakeCircle(GraphicsDevice device, int size, bool soft)
    {
        var pixels = new Color[size * size];
        float radius = size / 2f;

        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float distance = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(radius));
                float alpha = soft
                    ? MathF.Pow(Math.Clamp(1f - distance / radius, 0f, 1f), 1.6f)
                    : Math.Clamp(radius - distance, 0f, 1f);
                pixels[y * size + x] = Color.White * alpha;
            }
        }

        var texture = new Texture2D(device, size, size);
        texture.SetData(pixels);
        return texture;
    }
}
