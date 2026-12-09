namespace CherryForge.Core.Rigs;

// One part placed in a frame, in the frame's pixels (600x600, feet at 300,560, y down):
// the part's pivot goes at X,Y, then it's turned by Angle (radians, clockwise on screen) and scaled by Scale.
// Back = on the far side of the body, so it's drawn darker.
public sealed record PlacedPart(string Slot, RigPart Part, double X, double Y, double Angle, double Scale, bool Back);

// Works out where every part of a rig goes for one frame - the same maths as tools/rig.py, so a fighter
// drawn live matches their baked sprites to the pixel.
public static class RigLayout
{
    public const int FrameSize = 600;
    public const double AxisX = 300, AxisY = 560;

    // Each slot's bone: where it starts, which way it points (y up) and where it ends (if it has an end).
    public static IReadOnlyDictionary<string, (Joint Start, Joint Direction, Joint? End)> Bones(IReadOnlyDictionary<string, Joint> s)
    {
        static Joint Towards(Joint a, Joint b)
        {
            double dx = b.X - a.X, dy = b.Y - a.Y;
            double length = Math.Sqrt(dx * dx + dy * dy);
            if (length == 0)
                length = 1;
            return new Joint(dx / length, dy / length);
        }

        var spine = Towards(s["shoulder"], s["hip"]);
        var bones = new Dictionary<string, (Joint, Joint, Joint?)>
        {
            ["torso"] = (s["shoulder"], spine, s["hip"]),
            ["pelvis"] = (s["hip"], spine, null),
            ["head"] = (s["head"], Towards(s["head"], s["shoulder"]), null)
        };
        foreach (var side in new[] { "f", "b" })
        {
            Joint shoulder = s["shoulder"], elbow = s[$"{side}_elbow"], fist = s[$"{side}_fist"];
            Joint hip = s["hip"], knee = s[$"{side}_knee"], foot = s[$"{side}_foot"];
            bones[$"{side}_upper_arm"] = (shoulder, Towards(shoulder, elbow), elbow);
            bones[$"{side}_forearm"] = (elbow, Towards(elbow, fist), fist);
            bones[$"{side}_hand"] = (fist, Towards(elbow, fist), null);
            bones[$"{side}_thigh"] = (hip, Towards(hip, knee), knee);
            bones[$"{side}_shin"] = (knee, Towards(knee, foot), foot);
            bones[$"{side}_foot"] = (foot, Towards(knee, foot), null);
        }
        if (s.TryGetValue("weapon", out var weapon))
            bones["weapon"] = (s["f_fist"], Towards(s["f_fist"], weapon), weapon);
        return bones;
    }

    // Every part to draw for this sprite, back to front. impact = this frame actually lands a hit.
    public static IReadOnlyList<PlacedPart> Layout(RigDefinition rig, RigBody body, RigPose pose, string? sprite = null,
        string? active = null, bool impact = false)
    {
        var bones = Bones(Skeleton.Of(pose, body));
        string? hitting = impact && active != null && RigDefinition.ImpactSlots.TryGetValue(active, out var slot) ? slot : null;

        var placed = new List<PlacedPart>();
        foreach (var name in RigDefinition.Order)
        {
            if (!bones.TryGetValue(name, out var bone))
                continue;
            var partName = rig.PartFor(name, sprite, hitting);
            if (string.IsNullOrEmpty(partName) || !rig.Parts.TryGetValue(partName, out var part))
                continue;
            placed.Add(Place(name, part, bone, rig.PixelsPerUnit));
        }
        return placed;
    }

    public static PlacedPart Place(string slot, RigPart part, (Joint Start, Joint Direction, Joint? End) bone, double pixelsPerUnit)
    {
        var (start, direction, end) = bone;
        double ax = AxisX + start.X, ay = AxisY - start.Y;
        double angle, scale;

        if (part.HasTip && end is { } e)
        {
            // turned and stretched so the pivot sits on this joint and the tip on the next
            double bx = AxisX + e.X, by = AxisY - e.Y;
            double vpx = part.TipX!.Value - part.PivotX, vpy = part.TipY!.Value - part.PivotY;
            double vox = bx - ax, voy = by - ay;
            angle = Math.Atan2(voy, vox) - Math.Atan2(vpy, vpx);
            double vp = Math.Sqrt(vpx * vpx + vpy * vpy);
            scale = Math.Sqrt(vox * vox + voy * voy) / (vp == 0 ? 1 : vp);
        }
        else
        {
            // straight down in the picture follows the bone (the frame's y goes down, the bone's goes up)
            angle = Math.Atan2(-direction.X, -direction.Y);
            scale = 1.0 / pixelsPerUnit;
        }

        bool back = slot.StartsWith("b_") && part.Shade;
        return new PlacedPart(slot, part, ax, ay, angle, scale, back);
    }
}
