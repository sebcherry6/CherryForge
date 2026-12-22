namespace CherryForge.Core.Fight;

// Saving and restoring a fighter for rollback, plus its part of the desync checksum.
// Any new field that changes during a fight has to be added to all three of these,
// or rollback will quietly put the fighter back in the wrong state.
public sealed partial class Fighter
{
    public FighterSnapshot Save() => new()
    {
        X = X,
        Y = Y,
        VelX = VelX,
        VelY = VelY,
        Facing = Facing,
        Life = Life,
        Power = Power,
        ComboHits = ComboHits,
        ComboMoves = _comboMoves,
        ComboSource = _comboSource,
        MoveCount = MoveCount,
        State = State,
        StateTime = StateTime,
        ControlEnabled = ControlEnabled,
        HitPause = HitPause,
        IsKnockedOut = IsKnockedOut,
        StartedMoveThisTick = StartedMoveThisTick,
        Landed = Landed,
        Input = _input,
        Animation = Animation,
        AnimNumber = AnimNumber,
        FrameIndex = FrameIndex,
        AnimFinished = AnimFinished,
        FrameTick = _frameTick,
        LoopAnimation = _loopAnimation,
        AirAttackUsed = _airAttackUsed,
        ActiveState = ActiveState,
        ActiveHitDef = ActiveHitDef,
        HitDefConnected = _hitDefConnected,
        MoveContact = MoveContact,
        JuggleCount = JuggleCount,
        StunCrouching = _stunCrouching,
        Bounced = _bounced,
        WallBounce = _wallBounce,
        Overheated = Overheated,
        StunTime = _stunTime,
        SlideTime = _slideTime,
        Buff = _buff,
        BuffTime = _buffTime,
        ArmourHits = _armourHits,
        Commands = Commands.Save()
    };

    public void Restore(FighterSnapshot s)
    {
        X = s.X;
        Y = s.Y;
        VelX = s.VelX;
        VelY = s.VelY;
        Facing = s.Facing;
        Life = s.Life;
        Power = s.Power;
        ComboHits = s.ComboHits;
        _comboMoves = s.ComboMoves;
        _comboSource = s.ComboSource;
        MoveCount = s.MoveCount;
        State = s.State;
        StateTime = s.StateTime;
        ControlEnabled = s.ControlEnabled;
        HitPause = s.HitPause;
        IsKnockedOut = s.IsKnockedOut;
        StartedMoveThisTick = s.StartedMoveThisTick;
        Landed = s.Landed;
        _input = s.Input;
        Animation = s.Animation;
        AnimNumber = s.AnimNumber;
        FrameIndex = s.FrameIndex;
        AnimFinished = s.AnimFinished;
        _frameTick = s.FrameTick;
        _loopAnimation = s.LoopAnimation;
        _airAttackUsed = s.AirAttackUsed;
        ActiveState = s.ActiveState;
        ActiveHitDef = s.ActiveHitDef;
        _hitDefConnected = s.HitDefConnected;
        MoveContact = s.MoveContact;
        JuggleCount = s.JuggleCount;
        _stunCrouching = s.StunCrouching;
        _bounced = s.Bounced;
        _wallBounce = s.WallBounce;
        Overheated = s.Overheated;
        _stunTime = s.StunTime;
        _slideTime = s.SlideTime;
        _buff = s.Buff;
        _buffTime = s.BuffTime;
        _armourHits = s.ArmourHits;
        PendingSuperPause = 0;
        PendingFinish = null;
        PendingGrab = null;
        PendingProjectile = null;
        Commands.Restore(s.Commands);
    }

    // everything that affects what happens next goes into the checksum
    internal void AddTo(ref StateHash hash)
    {
        hash.Add(X.Raw);
        hash.Add(Y.Raw);
        hash.Add(VelX.Raw);
        hash.Add(VelY.Raw);
        hash.Add(Facing);
        hash.Add(Life);
        hash.Add(Power);
        hash.Add(ComboHits);
        hash.Add(_comboMoves);
        hash.Add(_comboSource);
        hash.Add(MoveCount);
        hash.Add((int)State);
        hash.Add(StateTime);
        hash.Add(HitPause);
        hash.Add(AnimNumber);
        hash.Add(FrameIndex);
        hash.Add(_frameTick);
        hash.Add(JuggleCount);
        hash.Add(ActiveState?.Number ?? -1);
        hash.Add(_hitDefConnected);
        hash.Add(IsKnockedOut);
        hash.Add(_buffTime);
        hash.Add(_armourHits);
        hash.Add(_buff?.SpeedPercent ?? 0);
        hash.Add(_buff?.DamagePercent ?? 0);
        hash.Add(_buff?.DefencePercent ?? 0);
        hash.Add(_wallBounce);
        hash.Add(Overheated);
    }
}
