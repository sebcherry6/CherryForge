namespace CherryForge.Core.Rigs;

// A point in a fighter's frame, in the fighter's own pixels: x forward, y UP from the floor.
public readonly record struct Joint(double X, double Y);

// A fighter's proportions, as tools/greybox.py's Body has them (saved in art/fighters/<id>/poses.json).
public sealed record RigBody(double Thigh, double Shin, double Torso, double Neck, double Head, double UpperArm,
    double Forearm, IReadOnlyDictionary<string, double> Width, double Weapon);

// One pose: angles in degrees, as tools/greybox.py's pose() writes them.
//   t = torso lean, h = head tilt, fs/fe = front shoulder/elbow, bs/be = back shoulder/elbow,
//   fh/fk = front hip/knee, bh/bk = back hip/knee, dx = hips shifted forward
public sealed record RigPose(double T, double H, double Fs, double Fe, double Bs, double Be,
    double Fh, double Fk, double Bh, double Bk, double Dx);

// Where every joint is for a pose - the same maths as skeleton() in tools/greybox.py, so a fighter drawn
// live in the game lines up exactly with the frames the tools bake.
public static class Skeleton
{
    public static IReadOnlyDictionary<string, Joint> Of(RigPose p, RigBody body)
    {
        var hip = new Joint(p.Dx, 0);
        double tr = Radians(p.T);
        var shoulder = new Joint(hip.X + body.Torso * Math.Sin(tr), hip.Y + body.Torso * Math.Cos(tr));
        double hr = Radians(p.T + p.H);
        var head = new Joint(shoulder.X + (body.Neck + body.Head) * Math.Sin(hr), shoulder.Y + (body.Neck + body.Head) * Math.Cos(hr));

        var s = new Dictionary<string, Joint> { ["hip"] = hip, ["shoulder"] = shoulder, ["head"] = head };
        (s["f_elbow"], s["f_fist"]) = Limb(shoulder, p.Fs, p.Fe, body.UpperArm, body.Forearm);
        (s["b_elbow"], s["b_fist"]) = Limb(shoulder, p.Bs, p.Be, body.UpperArm, body.Forearm);
        (s["f_knee"], s["f_foot"]) = Limb(hip, p.Fh, p.Fk, body.Thigh, body.Shin);
        (s["b_knee"], s["b_foot"]) = Limb(hip, p.Bh, p.Bk, body.Thigh, body.Shin);

        // whatever's in the front hand carries on along the forearm
        if (body.Weapon > 0)
        {
            var d = Direction(p.Fs + p.Fe);
            var fist = s["f_fist"];
            s["weapon"] = new Joint(fist.X + d.X * body.Weapon, fist.Y + d.Y * body.Weapon);
        }

        // put the lowest point of the body on the floor, so everything stands (or lies) on the axis
        double W(string name) => body.Width.TryGetValue(name, out var w) ? w : 0;
        double lowest = new[]
        {
            s["f_foot"].Y - W("foot"), s["b_foot"].Y - W("foot"),
            s["f_knee"].Y - W("thigh") / 2, s["b_knee"].Y - W("thigh") / 2,
            s["hip"].Y - W("torso") / 2, s["shoulder"].Y - W("torso") / 2,
            s["head"].Y - body.Head, s["f_fist"].Y - W("fist"), s["b_fist"].Y - W("fist")
        }.Min();

        return s.ToDictionary(kv => kv.Key, kv => new Joint(kv.Value.X, kv.Value.Y - lowest));
    }

    // an angle from straight down, positive forward -> a unit vector with y up
    public static Joint Direction(double angleDown)
    {
        double r = Radians(angleDown);
        return new Joint(Math.Sin(r), -Math.Cos(r));
    }

    private static (Joint Joint, Joint End) Limb(Joint start, double angle, double bend, double first, double second)
    {
        var d1 = Direction(angle);
        var joint = new Joint(start.X + d1.X * first, start.Y + d1.Y * first);
        var d2 = Direction(angle + bend);
        return (joint, new Joint(joint.X + d2.X * second, joint.Y + d2.Y * second));
    }

    private static double Radians(double degrees) => degrees * Math.PI / 180.0;
}
