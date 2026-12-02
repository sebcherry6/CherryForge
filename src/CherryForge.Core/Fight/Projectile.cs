using CherryForge.Core.Air;
using CherryForge.Core.Cns;
using CherryForge.Core.Numerics;

namespace CherryForge.Core.Fight;

// Something a fighter throws or fires: it flies on its own with its own animation, and hits like
// one of the fighter's moves. The Match owns them (Match.Projectiles.cs); this is one of them.
// Everything here is plain state so rollback can copy it (ProjectileSnapshot).
public sealed class Projectile
{
    public int Owner { get; }                 // player number of whoever fired it
    public ProjectileDefinition Definition { get; }

    public Fix X { get; private set; }
    public Fix Y { get; private set; }
    public Fix VelX { get; private set; }     // across the screen, not relative to facing
    public Fix VelY { get; private set; }
    public int Facing { get; }
    public Fix Scale { get; }                 // the owner's: boxes and the animation are in their pixels
    public int TimeLeft { get; private set; }
    public bool Spent { get; private set; }

    public AirAction? Animation { get; private set; }
    public int FrameIndex { get; private set; }
    private int _frameTick;

    public AirFrame? CurrentFrame => Animation?.Frames[FrameIndex];

    internal Projectile(int owner, ProjectileDefinition definition, AirAction? animation,
        Fix x, Fix y, Fix velX, Fix velY, int facing, Fix scale, int timeLeft, int frameIndex = 0, int frameTick = 0, bool spent = false)
    {
        Owner = owner;
        Definition = definition;
        Animation = animation;
        X = x;
        Y = y;
        VelX = velX;
        VelY = velY;
        Facing = facing;
        Scale = scale;
        TimeLeft = timeLeft;
        FrameIndex = animation == null ? 0 : Math.Clamp(frameIndex, 0, animation.Frames.Count - 1);
        _frameTick = frameTick;
        Spent = spent;
    }

    // fired by this fighter, at the move's offset in front of them
    internal static Projectile Fire(int owner, Fighter fighter, ProjectileDefinition definition)
    {
        var scale = fighter.Scale;
        return new Projectile(owner, definition, fighter.Character.FindAnimation(definition.Animation),
            fighter.X + Fix.FromFloat(definition.OffsetX) * scale * fighter.Facing,
            fighter.Y + Fix.FromFloat(definition.OffsetY) * scale,
            Fix.FromFloat(definition.VelocityX) * scale * fighter.Facing,
            Fix.FromFloat(definition.VelocityY) * scale,
            fighter.Facing, scale, definition.Life);
    }

    internal void Update()
    {
        if (Spent)
            return;

        X += VelX;
        Y += VelY;
        if (--TimeLeft <= 0)
            Spent = true;
        AdvanceAnimation();
    }

    internal void Spend() => Spent = true;

    // boxes from the current frame of its animation, in stage coordinates
    public IEnumerable<BoxF> AttackBoxes()
    {
        if (CurrentFrame is not { } frame)
            yield break;

        foreach (var box in frame.AttackBoxes)
        {
            Fix left = box.Left * Scale, top = box.Top * Scale, right = box.Right * Scale, bottom = box.Bottom * Scale;
            yield return Facing > 0
                ? new BoxF(X + left, Y + top, X + right, Y + bottom)
                : new BoxF(X - right, Y + top, X - left, Y + bottom);
        }
    }

    private void AdvanceAnimation()
    {
        if (Animation == null || Animation.Frames[FrameIndex].Time < 0)
            return;

        if (++_frameTick < Math.Max(1, Animation.Frames[FrameIndex].Time))
            return;

        _frameTick = 0;
        FrameIndex = FrameIndex + 1 >= Animation.Frames.Count ? Animation.LoopStart : FrameIndex + 1;
    }

    internal ProjectileSnapshot Save() =>
        new(Owner, Definition, X, Y, VelX, VelY, Facing, Scale, TimeLeft, FrameIndex, _frameTick, Spent);

    internal static Projectile Restore(ProjectileSnapshot s, Fighter owner) =>
        new(s.Owner, s.Definition, owner.Character.FindAnimation(s.Definition.Animation),
            s.X, s.Y, s.VelX, s.VelY, s.Facing, s.Scale, s.TimeLeft, s.FrameIndex, s.FrameTick, s.Spent);

    internal void AddTo(ref StateHash hash)
    {
        hash.Add(Owner);
        hash.Add(X.Raw);
        hash.Add(Y.Raw);
        hash.Add(VelX.Raw);
        hash.Add(VelY.Raw);
        hash.Add(Facing);
        hash.Add(TimeLeft);
        hash.Add(FrameIndex);
        hash.Add(_frameTick);
        hash.Add(Spent);
    }
}

public sealed record ProjectileSnapshot(int Owner, ProjectileDefinition Definition, Fix X, Fix Y, Fix VelX, Fix VelY,
    int Facing, Fix Scale, int TimeLeft, int FrameIndex, int FrameTick, bool Spent);
