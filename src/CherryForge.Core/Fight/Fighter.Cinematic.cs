using CherryForge.Core.Cns;
using CherryForge.Core.Numerics;

namespace CherryForge.Core.Fight;

// The fighter's side of a cinematic (Match.Cinematic.cs): while one runs, the Match decides where both
// fighters are and what they play, and they just animate.
public sealed partial class Fighter
{
    internal void EnterCinematic()
    {
        State = FighterState.Cinematic;
        StateTime = 0;
        ActiveState = null;
        ActiveHitDef = null;
        VelX = Fix.Zero;
        VelY = Fix.Zero;
        HitPause = 0;
    }

    // play this animation from the start (-1 = carry on with the current one)
    internal void Act(int anim)
    {
        if (anim < 0)
            return;
        ChangeAnim(HasAnim(anim) ? anim : 0, loop: false);
    }

    internal void CinematicStep()
    {
        StateTime++;
        AdvanceAnimation();
    }

    internal void MoveTo(Fix x, Fix y)
    {
        X = x;
        Y = y;
    }

    internal void FaceTowards(Fix x)
    {
        if (x != X)
            Facing = x > X ? 1 : -1;
    }

    // a beat's damage. It can't finish them off until the last beat, so the whole sequence always plays.
    internal void TakeCinematicDamage(int damage, Fighter attacker, bool canKill)
    {
        if (damage <= 0)
            return;
        // the sequence is part of the combo that started it, so it's scaled the same as the hit that did
        Life = Math.Max(canKill ? 0 : Math.Min(Life, 1), Life - ScaleDamage(damage, attacker) * ComboScalePercent / 100);
        if (Life == 0)
            IsKnockedOut = true;
        CheckOverheat();
    }

    // the attacker at the end: back on their feet, or dropping back down if the sequence left them in the air
    internal void LeaveCinematic()
    {
        if (Y < Fix.Zero)
        {
            _airAttackUsed = true;
            SetState(FighterState.Air, HasAnim(41) ? 41 : 0, loop: false);
        }
        else
        {
            SetState(FighterState.Stand, 0);
        }
    }

    // the victim at the end of a Heartfire: sent flying, landing like any knockdown
    internal void LaunchFromCinematic(Fix velX, Fix velY)
    {
        if (IsKnockedOut)
        {
            velY = Fix.Min(velY, KnockOutLift);
            velX = Fix.Min(velX, KnockOutPush);
        }
        VelX = velX;
        VelY = velY;
        _bounced = false;
        _wallBounce = false;
        JuggleCount = MaxJuggleHits; // nothing more off this one - they've had enough
        SetState(FighterState.Fall, HasAnim(5050) ? 5050 : 5000);
    }

    // the victim at the end of a Meltdown: left where they are, in their last pose, for the finish effect
    internal void HoldForFinish()
    {
        State = FighterState.Dazed;
        StateTime = 0;
        VelX = Fix.Zero;
        VelY = Fix.Zero;
    }
}
