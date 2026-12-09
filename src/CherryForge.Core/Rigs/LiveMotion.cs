namespace CherryForge.Core.Rigs;

// The movement a live fighter gets on top of their frames, so they don't move like a slideshow.
// All of it is drawing only: the fight still runs on the frames, their timing and their boxes.
//
//  - In-betweens: on the loose, looping moves (standing, walking, jumping, crouching, getting up) the pose
//    slides from one frame to the next instead of jumping. Attacks and hits keep their hard snaps - a punch
//    should arrive all at once.
//  - Breathing: standing, crouching and guarding, the chest rises and falls, the head and fists sway a little.
public static class LiveMotion
{
    private static readonly HashSet<string> Smoothed = new(StringComparer.OrdinalIgnoreCase)
    {
        "stand", "charge", "walk-forward", "walk-back", "crouch", "guard-stand", "guard-crouch", "jump-up", "jump-forward",
        "jump-back", "fall", "bounce", "get-up", "run", "intro", "win", "taunt", "dash-forward", "dash-back"
    };

    private static readonly HashSet<string> Breathing = new(StringComparer.OrdinalIgnoreCase)
    {
        "stand", "crouch", "guard-stand", "guard-crouch", "win", "taunt", "intro"
    };

    // "walk-forward-3" -> "walk-forward"
    public static string AnimationOf(string sprite)
    {
        int dash = sprite.LastIndexOf('-');
        return dash > 0 && int.TryParse(sprite.AsSpan(dash + 1), out _) ? sprite[..dash] : sprite;
    }

    public static bool Smooths(string sprite) => Smoothed.Contains(AnimationOf(sprite));

    public static RigPose Lerp(RigPose a, RigPose b, double t)
    {
        t = Math.Clamp(t, 0, 1);
        double L(double x, double y) => x + (y - x) * t;
        return new RigPose(L(a.T, b.T), L(a.H, b.H), L(a.Fs, b.Fs), L(a.Fe, b.Fe), L(a.Bs, b.Bs), L(a.Be, b.Be),
            L(a.Fh, b.Fh), L(a.Fk, b.Fk), L(a.Bh, b.Bh), L(a.Bk, b.Bk), L(a.Dx, b.Dx));
    }

    // a slow breath (about every two and a half seconds) - phase keeps two fighters from breathing in step
    public static RigPose Breathe(RigPose p, string sprite, long tick, int phase = 0)
    {
        if (!Breathing.Contains(AnimationOf(sprite)))
            return p;
        double t = (tick + phase) * (2 * Math.PI / 150);
        double breath = Math.Sin(t);
        double sway = Math.Sin(t * 0.5 + 1.3);
        return p with
        {
            T = p.T + breath * 1.4,
            H = p.H - breath * 1.8 + sway * 1.2,
            Fs = p.Fs + breath * 2.5 + sway * 1.5,
            Fe = p.Fe - breath * 2,
            Bs = p.Bs + breath * 2 - sway * 1.2,
            Be = p.Be - breath * 1.5
        };
    }
}
