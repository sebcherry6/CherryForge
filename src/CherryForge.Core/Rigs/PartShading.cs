namespace CherryForge.Core.Rigs;

// Light maps for one body part, worked out from nothing but its outline - so a hand-drawn part gets lit
// without anyone painting a normal map.
//
// The idea: treat the part as a soft rounded shape, highest along its middle and falling away to its edges
// (the further a pixel is from the outline, the higher it is). The slope of that shape says which way each
// pixel faces. For each of Directions light directions we store how much every pixel catches the light,
// 0-255. In the game, a light from any angle is a mix of the two nearest maps, added on top of the part.
public static class PartShading
{
    public const int Directions = 8;

    // how far towards the viewer the light comes from - higher lights more of the front, lower is more of a rim
    private const double LightZ = 0.45;

    // Angle of map i, in the part's own pixels: 0 = from the right (+x), turning clockwise on screen (y down).
    public static double AngleOf(int index) => index * 2 * Math.PI / Directions;

    // bands = 0 for smooth light, or how many hard steps it comes in (3 suits the inked, cel-shaded parts)
    public static byte[][] Build(byte[] alpha, int width, int height, int bands = 0)
    {
        var heights = Heights(alpha, width, height, out double thickness);
        var maps = new byte[Directions][];
        for (int i = 0; i < Directions; i++)
            maps[i] = new byte[width * height];

        // steeper slopes for thicker parts, so a torso and a finger both read as round
        double steep = Math.Max(2.0, thickness * 0.9);
        var lights = Enumerable.Range(0, Directions).Select(i =>
        {
            double a = AngleOf(i);
            double lx = Math.Cos(a), ly = Math.Sin(a);
            double length = Math.Sqrt(lx * lx + ly * ly + LightZ * LightZ);
            return (X: lx / length, Y: ly / length, Z: LightZ / length);
        }).ToArray();
        double flat = lights[0].Z; // what a pixel facing straight out gets - taken off so only the lit side shows

        for (int y = 1; y < height - 1; y++)
        {
            for (int x = 1; x < width - 1; x++)
            {
                int i = y * width + x;
                if (alpha[i] < 16)
                    continue;

                double gx = (heights[i + 1] - heights[i - 1]) * 0.5 * steep;
                double gy = (heights[i + width] - heights[i - width]) * 0.5 * steep;
                double nx = -gx, ny = -gy, nz = 1;
                double n = Math.Sqrt(nx * nx + ny * ny + nz * nz);
                nx /= n;
                ny /= n;
                nz /= n;

                for (int d = 0; d < Directions; d++)
                {
                    var l = lights[d];
                    double lit = nx * l.X + ny * l.Y + nz * l.Z;
                    double amount = Math.Clamp((lit - flat) / (1 - flat), 0, 1);
                    amount = Math.Pow(amount, 1.6);
                    if (bands > 0)
                        amount = Math.Round(amount * bands) / bands;
                    amount *= alpha[i] / 255.0;
                    maps[d][i] = (byte)Math.Round(amount * 255);
                }
            }
        }
        return maps;
    }

    // 0 at the outline up to 1 along the middle, shaped like the cross-section of a tube (a quarter circle)
    public static double[] Heights(byte[] alpha, int width, int height, out double thickness)
    {
        var distance = DistanceInside(alpha, width, height);
        double deepest = distance.Length == 0 ? 0 : distance.Max();
        thickness = Math.Max(1, deepest);

        var heights = new double[distance.Length];
        for (int i = 0; i < distance.Length; i++)
        {
            double t = Math.Min(1, distance[i] / thickness);
            heights[i] = Math.Sqrt(1 - (1 - t) * (1 - t));
        }
        return Blur(Blur(heights, width, height), width, height);
    }

    // how far each pixel inside the part is from the nearest see-through pixel (a two-pass chamfer distance)
    public static double[] DistanceInside(byte[] alpha, int width, int height)
    {
        const double straight = 1.0, diagonal = 1.41421356;
        var d = new double[width * height];
        for (int i = 0; i < d.Length; i++)
            d[i] = alpha[i] < 16 ? 0 : double.MaxValue / 4;

        double At(int x, int y) => x < 0 || y < 0 || x >= width || y >= height ? 0 : d[y * width + x];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int i = y * width + x;
                if (d[i] == 0)
                    continue;
                d[i] = Math.Min(d[i], Math.Min(At(x - 1, y) + straight, At(x, y - 1) + straight));
                d[i] = Math.Min(d[i], Math.Min(At(x - 1, y - 1) + diagonal, At(x + 1, y - 1) + diagonal));
            }
        }
        for (int y = height - 1; y >= 0; y--)
        {
            for (int x = width - 1; x >= 0; x--)
            {
                int i = y * width + x;
                if (d[i] == 0)
                    continue;
                d[i] = Math.Min(d[i], Math.Min(At(x + 1, y) + straight, At(x, y + 1) + straight));
                d[i] = Math.Min(d[i], Math.Min(At(x + 1, y + 1) + diagonal, At(x - 1, y + 1) + diagonal));
            }
        }
        return d;
    }

    private static double[] Blur(double[] values, int width, int height)
    {
        var result = new double[values.Length];
        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                double sum = 0;
                int count = 0;
                for (int dy = -1; dy <= 1; dy++)
                {
                    for (int dx = -1; dx <= 1; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx < 0 || yy < 0 || xx >= width || yy >= height)
                            continue;
                        sum += values[yy * width + xx];
                        count++;
                    }
                }
                result[y * width + x] = sum / count;
            }
        }
        return result;
    }

    // Which two maps to mix for a light coming from this angle (part pixels), and how much of the second.
    public static (int First, int Second, double Mix) Pick(double angle)
    {
        double step = 2 * Math.PI / Directions;
        double a = angle % (2 * Math.PI);
        if (a < 0)
            a += 2 * Math.PI;
        int first = (int)Math.Floor(a / step) % Directions;
        double mix = a / step - Math.Floor(a / step);
        return (first, (first + 1) % Directions, mix);
    }
}
