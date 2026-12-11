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

    // a beam's hits: how many it has left, and ticks until the next one can land
    public int HitsLeft { get; private set; }
    public int Cooldown { get; private set; }

    // where it was fired from - a beam is drawn all the way back to here, and follows the hands that are
    // still pouring it out
    public Fix StartX { get; private set; }
    public Fix StartY { get; private set; }

    // the move that fired it (its state number) - a beam only lasts as long as its owner keeps that up
    public int FiredFrom { get; }
    public int Age { get; private set; }

    public AirAction? Animation { get; private set; }
    public int FrameIndex { get; private set; }
    private int _frameTick;

    public AirFrame? CurrentFrame => Animation?.Frames[FrameIndex];

    internal Projectile(int owner, ProjectileDefinition definition, AirAction? animation,
        Fix x, Fix y, Fix velX, Fix velY, int facing, Fix scale, int timeLeft, int frameIndex = 0, int frameTick = 0, bool spent = false,
        int? hitsLeft = null, int cooldown = 0, Fix? startX = null, Fix? startY = null, int age = 0, int firedFrom = -1)
    {
        FiredFrom = firedFrom;
        HitsLeft = hitsLeft ?? definition.Hits;
        Cooldown = cooldown;
        StartX = startX ?? x;
        StartY = startY ?? y;
        Age = age;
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
            fighter.Facing, scale, definition.Life, firedFrom: fighter.ActiveState?.Number ?? -1);
    }

    // a beam's back end stays in the hands of whoever's firing it
    internal void HoldAt(Fighter fighter)
    {
        StartX = fighter.X + Fix.FromFloat(Definition.OffsetX) * Scale * fighter.Facing;
        StartY = fighter.Y + Fix.FromFloat(Definition.OffsetY) * Scale;
    }

    internal void Update()
    {
        if (Spent)
            return;

        X += VelX;
        Y += VelY;
        Age++;
        if (Cooldown > 0)
            Cooldown--;
        if (--TimeLeft <= 0)
            Spent = true;
        AdvanceAnimation();
    }

    internal void Spend() => Spent = true;

    public bool CanHitNow => !Spent && Cooldown == 0;
    public bool IsLastHit => HitsLeft <= 1;

    // one of its hits landed (or met something): a beam carries on until it's used them all up
    internal void UseHit()
    {
        HitsLeft--;
        Cooldown = Definition.Every;
        if (HitsLeft <= 0)
            Spent = true;
    }

    // boxes from the current frame of its animation, in stage coordinates
    public IEnumerable<BoxF> AttackBoxes()
    {
        // pure energy: one box of its own
        if (Definition.Box is { } own)
        {
            Fix l = Fix.FromFloat(own[0]) * Scale, t = Fix.FromFloat(own[1]) * Scale,
                r = Fix.FromFloat(own[2]) * Scale, b = Fix.FromFloat(own[3]) * Scale;
            // a beam is solid all the way back to the hands that fired it: anyone it's passed through
            // stays in it, and keeps getting hit while it lasts
            if (Definition.Energy is { IsBeam: true })
            {
                yield return Facing > 0 ? new BoxF(StartX, Y + t, X + r, Y + b) : new BoxF(X - r, Y + t, StartX, Y + b);
                yield break;
            }
            yield return Facing > 0 ? new BoxF(X + l, Y + t, X + r, Y + b) : new BoxF(X - r, Y + t, X - l, Y + b);
            yield break;
        }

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
        new(Owner, Definition, X, Y, VelX, VelY, Facing, Scale, TimeLeft, FrameIndex, _frameTick, Spent)
        {
            HitsLeft = HitsLeft,
            Cooldown = Cooldown,
            StartX = StartX,
            StartY = StartY,
            Age = Age,
            FiredFrom = FiredFrom
        };

    internal static Projectile Restore(ProjectileSnapshot s, Fighter owner) =>
        new(s.Owner, s.Definition, owner.Character.FindAnimation(s.Definition.Animation),
            s.X, s.Y, s.VelX, s.VelY, s.Facing, s.Scale, s.TimeLeft, s.FrameIndex, s.FrameTick, s.Spent,
            s.HitsLeft, s.Cooldown, s.StartX, s.StartY, s.Age, s.FiredFrom);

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
        hash.Add(HitsLeft);
        hash.Add(Cooldown);
        hash.Add(Age);
        hash.Add(FiredFrom);
        hash.Add(StartX.Raw);
    }
}

public sealed record ProjectileSnapshot(int Owner, ProjectileDefinition Definition, Fix X, Fix Y, Fix VelX, Fix VelY,
    int Facing, Fix Scale, int TimeLeft, int FrameIndex, int FrameTick, bool Spent)
{
    public int HitsLeft { get; init; } = 1;
    public int Cooldown { get; init; }
    public Fix StartX { get; init; }
    public Fix StartY { get; init; }
    public int Age { get; init; }
    public int FiredFrom { get; init; } = -1;
}
