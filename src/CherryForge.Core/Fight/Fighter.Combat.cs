using CherryForge.Core.Cns;
using CherryForge.Core.Numerics;

namespace CherryForge.Core.Fight;

// Hit boxes, getting hit, blocking and knockdowns.
public sealed partial class Fighter
{
    // how many extra hits a falling fighter can take before attacks pass through
    private const int MaxJuggleHits = 3;

    private bool _hitDefConnected;
    private bool _stunCrouching;
    private bool _bounced;
    private bool _wallBounce;   // set by a wall-bounce hit, used up when they reach the edge
    private int _stunTime;
    private int _slideTime;

    public StateDefinition? ActiveState { get; private set; }
    public HitDefinition? ActiveHitDef { get; private set; }

    // true once the current move has hit or been blocked
    public bool MoveContact { get; private set; }
    public int JuggleCount { get; private set; }

    // ---- combos ----------------------------------------------------------------------------
    // ComboHits is the counter on screen: hits taken in a row without getting free.
    // Damage scaling goes by moves rather than hits, so a beam or a three-hit special counts once:
    // the first two moves of a combo do full damage, then each move after that does 10% less, down to half.
    public int ComboHits { get; private set; }
    private int _comboMoves;
    private int _comboSource;   // the move the last hit came from (Fighter.MoveCount, or minus a projectile's move)

    // How far a hit shoves them back, as a share of the move's own push: a bit less than the moves were made
    // with, and less again once they're already in a combo, so the next hit in a chain can still reach.
    // Blocking pushes the full amount.
    public const int HitPushPercent = 60, ComboPushPercent = 40;

    public const int FullDamageMoves = 2;
    public const int ScalingPerMove = 10;
    public const int ScalingFloor = 50;

    public int ComboScalePercent =>
        Math.Max(ScalingFloor, 100 - ScalingPerMove * Math.Max(0, _comboMoves - FullDamageMoves));

    // still stuck in the combo: being hit, knocked flying or lying there
    public bool InCombo => ComboHits > 0 && State is FighterState.HitStun or FighterState.Fall or FighterState.Down;

    private void CountComboHit(Fighter attacker, int firedFrom)
    {
        if (!InCombo)
        {
            ComboHits = 0;
            _comboMoves = 0;
            _comboSource = 0;
        }

        int source = firedFrom != 0 ? -firedFrom : attacker.MoveCount;
        ComboHits++;
        if (source != _comboSource || source == 0)
            _comboMoves++;
        _comboSource = source;
    }

    // meter for a hit: the one who landed it gets the most, the one taking it gets half
    private void ShareMeter(Fighter attacker, int damage)
    {
        attacker.GainPower(damage);
        GainPower(damage / 2);
    }

    public bool IsThreatening => State == FighterState.Attack && ActiveState?.IsAttack == true;
    public bool CanHit => State == FighterState.Attack && ActiveHitDef != null && !_hitDefConnected;

    public bool IsCrouching =>
        State == FighterState.Crouch
        || (State == FighterState.Guard && AnimNumber == 131)
        || (State == FighterState.Attack && ActiveState?.Type == 'C')
        || (State is FighterState.HitStun or FighterState.GuardHit && _stunCrouching);

    // shake on the spot while frozen by a hit, like MUGEN does
    public bool IsShaking => HitPause > 0 && State is FighterState.HitStun or FighterState.Fall or FighterState.GuardHit;

    // the current frame's Clsn boxes in stage coordinates, mirrored when facing left
    public IEnumerable<BoxF> AttackBoxes() => WorldBoxes(attack: true);
    public IEnumerable<BoxF> HurtBoxes() => WorldBoxes(attack: false);

    private IEnumerable<BoxF> WorldBoxes(bool attack)
    {
        var frame = CurrentFrame;
        if (frame == null)
            yield break;

        foreach (var box in attack ? frame.AttackBoxes : frame.HurtBoxes)
        {
            // boxes are in the fighter's own pixels
            Fix left = box.Left * Scale, top = box.Top * Scale, right = box.Right * Scale, bottom = box.Bottom * Scale;
            yield return Facing > 0
                ? new BoxF(X + left, Y + top, X + right, Y + bottom)
                : new BoxF(X - right, Y + top, X - left, Y + bottom);
        }
    }

    // called by the Match on the attacker once its HitDef has hit or been blocked
    internal void OnHitConnected(HitDefinition hit)
    {
        _hitDefConnected = true;
        MoveContact = true;
        HitPause = hit.AttackerPause;
    }

    // hitFrom = where the hit came from, when it isn't the attacker themselves (a projectile),
    // firedFrom = the move that fired that projectile
    internal HitOutcome ReceiveHit(Fighter attacker, HitDefinition hit, Fix? hitFrom = null, int firedFrom = 0)
    {
        if (State is FighterState.GetUp or FighterState.Intro or FighterState.Win)
            return HitOutcome.Missed;

        char stance = CurrentStance();
        if (!hit.CanHit(stance))
            return HitOutcome.Missed;
        if (stance == 'F' && JuggleCount >= MaxJuggleHits)
            return HitOutcome.Missed;

        var source = hitFrom ?? attacker.X;
        int towardAttacker = source > X ? 1 : source < X ? -1 : -attacker.Facing;

        if (TryCounter(hit, towardAttacker))
            return HitOutcome.Countered;

        if (TryArmour(attacker, hit))
            return HitOutcome.Armoured;

        if (CanGuardNow() && IsHoldingAwayFrom(towardAttacker) && hit.CanBeGuarded(stance))
        {
            TakeGuardedHit(attacker, hit, towardAttacker);
            return HitOutcome.Guarded;
        }

        TakeHit(attacker, hit, towardAttacker, firedFrom);
        return HitOutcome.Hit;
    }

    private char CurrentStance()
    {
        if (State is FighterState.Down)
            return 'D';
        if (State is FighterState.Fall)
            return 'F';
        if (IsAirborne)
            return 'A';
        return IsCrouching ? 'L' : 'H';
    }

    private bool CanGuardNow() =>
        ControlEnabled && State is FighterState.Stand or FighterState.Walk or FighterState.Crouch
            or FighterState.Guard or FighterState.GuardHit or FighterState.Land or FighterState.Air;

    private bool IsHoldingAwayFrom(int towardAttacker)
    {
        bool left = _input.IsHeld(InputButtons.Left);
        bool right = _input.IsHeld(InputButtons.Right);
        return towardAttacker > 0 ? left && !right : right && !left;
    }

    private void TakeGuardedHit(Fighter attacker, HitDefinition hit, int towardAttacker)
    {
        Facing = towardAttacker;
        bool crouching = IsCrouching;
        bool airborne = IsAirborne;

        // chip damage can't finish someone off
        if (hit.GuardDamage > 0)
            Life = Math.Max(1, Life - ScaleDamage(hit.GuardDamage, attacker));
        CheckOverheat();

        SetState(FighterState.GuardHit, airborne ? 152 : crouching ? 151 : 150, loop: false);
        _stunCrouching = crouching;
        _stunTime = hit.GroundHitTime;
        _slideTime = hit.GroundSlideTime;
        // push-back is in the attacker's pixels
        VelX = (airborne ? Fix.FromFloat(hit.AirVelocityX) * Fix.Half : Fix.FromFloat(hit.GroundVelocityX)) * attacker.Scale;
        HitPause = hit.DefenderPause;
        // blocking builds a little meter on both sides
        GainPower(hit.Damage / 4);
        attacker.GainPower(hit.Damage / 4);
    }

    private void TakeHit(Fighter attacker, HitDefinition hit, int towardAttacker, int firedFrom)
    {
        Facing = towardAttacker;
        bool wasAirborne = IsAirborne || State == FighterState.Fall;
        bool wasDown = State == FighterState.Down;
        bool crouching = IsCrouching;

        CountComboHit(attacker, firedFrom);
        int damage = ScaleDamage(hit.Damage, attacker) * ComboScalePercent / 100;
        Life = Math.Max(0, Life - damage);
        ShareMeter(attacker, damage);
        HitPause = hit.DefenderPause;

        if (Life == 0)
            IsKnockedOut = true;
        CheckOverheat();

        if (IsKnockedOut || hit.Fall || wasAirborne || wasDown || hit.GroundType == HitHeight.Trip)
        {
            KnockDown(hit, wasAirborne, attacker.Scale);
            return;
        }

        int strength = Math.Min((int)hit.AnimType, 2);
        int anim = (crouching ? 5020 : hit.GroundType == HitHeight.Low ? 5010 : 5000) + strength;

        SetState(FighterState.HitStun, HasAnim(anim) ? anim : 5000, loop: false);
        _stunCrouching = crouching;
        _stunTime = hit.GroundHitTime;
        _slideTime = hit.GroundSlideTime;
        VelX = Fix.FromFloat(hit.GroundVelocityX) * attacker.Scale * (ComboHits > 1 ? ComboPushPercent : HitPushPercent) / 100;
        VelY = Fix.Zero;
        JuggleCount = 0;
    }

    // scale = the attacker's, because the hit's velocities are written in its pixels
    private void KnockDown(HitDefinition hit, bool wasAirborne, Fix scale)
    {
        var velX = Fix.FromFloat(wasAirborne ? hit.AirVelocityX : hit.GroundVelocityX) * scale;
        var velY = Fix.FromFloat(wasAirborne ? hit.AirVelocityY : hit.GroundVelocityY) * scale;

        // every knockdown leaves the ground at least a little
        if (velY >= -Fix.One)
            velY = KnockdownLift;

        // a KO sends them flying a bit more
        if (IsKnockedOut)
        {
            velY = Fix.Min(velY, KnockOutLift);
            velX = Fix.Min(velX, KnockOutPush);
        }

        if (State == FighterState.Fall)
            JuggleCount++;

        VelX = velX;
        VelY = velY;
        _bounced = false;
        _wallBounce = hit.WallBounce;
        SetState(FighterState.Fall, HasAnim(5050) ? 5050 : 5000);
    }

    private void LandFromFall()
    {
        // first touch of the ground bounces, the second one lies them down
        if (!_bounced && VelY > BounceSpeed)
        {
            _bounced = true;
            VelY = -Fix.Min(VelY * BounceKeep, BounceMax);
            VelX *= BounceSlide;
            ChangeAnim(HasAnim(5101) ? 5101 : 5050, loop: false);
            Landed = true;
            return;
        }

        VelX = Fix.Zero;
        VelY = Fix.Zero;
        JuggleCount = 0;
        SetState(FighterState.Down, HasAnim(5110) ? 5110 : 5050);
        Landed = true;
    }

    // set for one tick when a falling fighter hits the floor, so the game can shake the screen
    public bool Landed { get; private set; }

    // The Match calls this after clamping everyone to the screen. A fighter knocked flying by a
    // wall-bounce hit who's reached the edge comes back off it, up and towards the middle.
    internal bool TryWallBounce(Fix min, Fix max)
    {
        if (!_wallBounce || State != FighterState.Fall)
            return false;

        var travelling = VelX * Facing; // which way they're actually moving across the screen
        bool atEdge = (travelling < Fix.Zero && X <= min) || (travelling > Fix.Zero && X >= max);
        if (!atEdge)
            return false;

        _wallBounce = false;
        VelX = -VelX * WallBounceKeep;
        VelY = Fix.Min(VelY, WallBounceLift);
        ChangeAnim(HasAnim(5050) ? 5050 : 5000, loop: false);
        return true;
    }

    private void UpdateStun()
    {
        // slide back for the slide time, then slow down
        if (StateTime > _slideTime)
            VelX *= SlideSlowdown;

        if (StateTime < _stunTime || IsAirborne)
            return;

        if (State == FighterState.GuardHit && ControlEnabled && HoldingBack)
            SetState(FighterState.Guard, _stunCrouching ? 131 : 130);
        else if (_stunCrouching)
            SetState(FighterState.Crouch, 11);
        else
            SetState(FighterState.Stand, 0);
    }

    // damage x attack / defence, rounded, in whole numbers only
    // damage * attack / defence, rounded, with any buffs on either side folded in.
    // At 100% the extra factors cancel exactly, so unbuffed damage is the same as it always was.
    private int ScaleDamage(int damage, Fighter attacker)
    {
        long attack = (long)attacker.Constants.Attack * attacker.DamagePercent * attacker.OverheatPercent;
        long defence = (long)Constants.Defence * DefencePercent * 100;
        return (int)((damage * attack * 2 + defence) / (2 * defence));
    }

    // knockdown and bounce feel - not from the character files
    private static readonly Fix KnockdownLift = -4;
    private static readonly Fix KnockOutLift = Fix.FromFloat(-5.5f);
    private static readonly Fix KnockOutPush = Fix.FromFloat(-2.5f);
    private static readonly Fix BounceSpeed = Fix.FromFloat(2.5f);
    private static readonly Fix BounceKeep = Fix.FromFloat(0.45f);
    private static readonly Fix BounceMax = 4;
    private static readonly Fix BounceSlide = Fix.FromFloat(0.6f);
    private static readonly Fix SlideSlowdown = Fix.FromFloat(0.75f);
    private static readonly Fix WallBounceKeep = Fix.FromFloat(0.4f);
    private static readonly Fix WallBounceLift = Fix.FromFloat(-4.5f);

    // win poses and time-over losses, called by the Match at the end of a round
    internal void Celebrate() => SetState(FighterState.Win, HasAnim(181) ? 181 : HasAnim(180) ? 180 : 0, loop: false);

    internal void LoseOnTime() => SetState(FighterState.Lose, HasAnim(170) ? 170 : 0, loop: false);

    // free to act: standing, walking, crouching, blocking or jumping - not hit, attacking or on the floor
    public bool IsNeutral =>
        !IsKnockedOut && State is FighterState.Stand or FighterState.Walk or FighterState.Crouch
            or FighterState.Guard or FighterState.Land or FighterState.Run or FighterState.JumpStart or FighterState.Air;

    // the Combat Lab never lets anyone lose: a KO'd fighter gets back up with full health
    internal void Revive()
    {
        IsKnockedOut = false;
        Life = MaxLife;
    }

    internal bool IsReadyForPose =>
        !IsAirborne && State is FighterState.Stand or FighterState.Walk or FighterState.Crouch
            or FighterState.Guard or FighterState.Land or FighterState.Run;
}
