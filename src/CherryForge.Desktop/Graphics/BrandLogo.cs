using CherryForge.Branding;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// The WebCherry "code cherry" mark: ‹●› - two chevrons around a cherry with a stem.
public static class BrandLogo
{
    public static void Draw(SpriteBatch batch, Primitives primitives, Vector2 centre, float size)
    {
        float s = size / 2f;
        float thickness = Math.Max(2f, s * 0.18f);
        var chevron = BrandColours.SecondaryAccent;

        // ‹
        primitives.Line(batch, centre + new Vector2(-s * 1.1f, -s * 0.55f), centre + new Vector2(-s * 1.55f, 0), chevron, thickness);
        primitives.Line(batch, centre + new Vector2(-s * 1.55f, 0), centre + new Vector2(-s * 1.1f, s * 0.55f), chevron, thickness);

        // ›
        primitives.Line(batch, centre + new Vector2(s * 1.1f, -s * 0.55f), centre + new Vector2(s * 1.55f, 0), chevron, thickness);
        primitives.Line(batch, centre + new Vector2(s * 1.55f, 0), centre + new Vector2(s * 1.1f, s * 0.55f), chevron, thickness);

        // the cherry, its stem and a little highlight
        var cherry = centre + new Vector2(0, s * 0.18f);
        float radius = s * 0.42f;
        primitives.Line(batch, cherry + new Vector2(0, -radius * 0.8f), centre + new Vector2(s * 0.25f, -s * 0.75f),
            BrandColours.Text, Math.Max(1.5f, s * 0.09f));
        primitives.Dot(batch, cherry, radius * 2.2f, BrandColours.PrimaryAccent * 0.35f, soft: true);
        primitives.Dot(batch, cherry, radius, BrandColours.PrimaryAccent);
        primitives.Dot(batch, cherry + new Vector2(-radius * 0.35f, -radius * 0.35f), radius * 0.28f, BrandColours.SecondaryAccent);
    }
}
