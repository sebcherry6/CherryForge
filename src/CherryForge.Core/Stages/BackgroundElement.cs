using CherryForge.Core.Text;

namespace CherryForge.Core.Stages;

// One [BG ...] element from a stage .def.
// Start is where the sprite's axis goes, measured from the top centre of the screen.
// Delta is how far it scrolls per pixel of camera movement - lower means further away.
public sealed record BackgroundElement
{
    public string Name { get; init; } = "";
    public BackgroundType Type { get; init; } = BackgroundType.Normal;
    public int SpriteGroup { get; init; }
    public int SpriteNumber { get; init; }

    // 0 = behind the fighters, 1 = in front of them
    public int Layer { get; init; }

    public float StartX { get; init; }
    public float StartY { get; init; }
    public float DeltaX { get; init; } = 1;
    public float DeltaY { get; init; } = 1;
    public float VelocityX { get; init; }
    public float VelocityY { get; init; }

    // 0 = no tiling, 1 = repeat forever, n > 1 = repeat n times
    public int TileX { get; init; }
    public int TileY { get; init; }
    public int TileSpacingX { get; init; }
    public int TileSpacingY { get; init; }

    // when false, colour 0 is drawn as a solid colour instead of being see-through
    public bool Mask { get; init; }

    public BackgroundBlend Blend { get; init; } = BackgroundBlend.None;
    public float Opacity { get; init; } = 1;

    // parallax floors: how much the delta is scaled at the top and bottom rows of the sprite
    public float XScaleTop { get; init; } = 1;
    public float XScaleBottom { get; init; } = 1;

    public static BackgroundElement FromSection(IniSection section)
    {
        var sprite = section.GetFloats("spriteno", 2, 0);
        var start = section.GetFloats("start", 2, 0);
        var delta = section.GetFloats("delta", 2, 1);
        var velocity = section.GetFloats("velocity", 2, 0);
        var tile = section.GetFloats("tile", 2, 0);
        var spacing = section.GetFloats("tilespacing", 2, 0);
        var xscale = section.GetFloats("xscale", 2, 1);
        var alpha = section.GetFloats("alpha", 2, 256);
        var (blend, opacity) = ParseBlend(section.GetText("trans", "none"), alpha);

        return new BackgroundElement
        {
            Name = section.Name,
            Type = section.GetText("type", "normal").ToLowerInvariant() switch
            {
                "parallax" => BackgroundType.Parallax,
                "anim" => BackgroundType.Anim,
                "dummy" => BackgroundType.Dummy,
                _ => BackgroundType.Normal
            },
            SpriteGroup = (int)sprite[0],
            SpriteNumber = (int)sprite[1],
            Layer = section.GetInt("layerno", 0),
            StartX = start[0],
            StartY = start[1],
            DeltaX = delta[0],
            DeltaY = delta[1],
            VelocityX = velocity[0],
            VelocityY = velocity[1],
            TileX = (int)tile[0],
            TileY = (int)tile[1],
            TileSpacingX = (int)spacing[0],
            TileSpacingY = (int)spacing[1],
            Mask = section.GetBool("mask", false),
            Blend = blend,
            Opacity = opacity,
            XScaleTop = xscale[0],
            XScaleBottom = xscale[1]
        };
    }

    // addalpha with values that add up to 256 (like 128,128) is just a see-through blend,
    // anything else gets treated as additive
    private static (BackgroundBlend, float) ParseBlend(string trans, float[] alpha) => trans.Trim().ToLowerInvariant() switch
    {
        "add" => (BackgroundBlend.Add, 1f),
        "add1" => (BackgroundBlend.Add, 0.5f),
        "sub" => (BackgroundBlend.Subtract, 1f),
        "addalpha" when Math.Abs(alpha[0] + alpha[1] - 256) < 1 => (BackgroundBlend.None, alpha[0] / 256f),
        "addalpha" => (BackgroundBlend.Add, alpha[0] / 256f),
        _ => (BackgroundBlend.None, 1f)
    };
}

public enum BackgroundType { Normal, Parallax, Anim, Dummy }

public enum BackgroundBlend { None, Add, Subtract }
