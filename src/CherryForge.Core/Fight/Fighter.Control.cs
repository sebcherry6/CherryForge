using CherryForge.Core.Cmd;
using CherryForge.Core.Cns;
using CherryForge.Core.Numerics;

namespace CherryForge.Core.Fight;

// Turning input into movement and moves.
// Normals use MUGEN's standard state numbers (200 = standing x, 400 = crouching x, 600 = air x...),
// specials come from the character's CMD file.
public sealed partial class Fighter
{
    // MUGEN's standard numbering for normals: x = +0, y = +10, z = +20, a = +30, b = +40, c = +50
    private static readonly (InputButtons Button, int Offset)[] NormalButtons =
    {
        (InputButtons.B, 40), (InputButtons.Y, 10), (InputButtons.A, 30),
        (InputButtons.X, 0), (InputButtons.C, 50), (InputButtons.Z, 20)
    };

    // how close an attacking opponent has to be before holding back means guarding instead of walking away
    private static readonly Fix GuardRange = 160;

    private bool _airAttackUsed;

    private int Direction => _input.RelativeDirection(Facing);
    private bool HoldingForward => Direction is 3 or 6 or 9;
    private bool HoldingBack => Direction is 1 or 4 or 7;
    private bool HoldingDown => Direction is 1 or 2 or 3;
    private bool HoldingUp => Direction is 7 or 8 or 9;

    private void HandleGroundControl(Fighter opponent)
    {
        if (!ControlEnabled)
        {
            EnterStand();
            return;
        }

        if (TryStartCharge() || TryStartThrow() || TryStartSpecial(inAir: false)
            || TryStartNormal(baseState: HoldingDown ? 400 : 200))
            return;

        if (HoldingBack && ((opponent.IsThreatening && Fix.Abs(opponent.X - X) < GuardRange) || ProjectileIncoming))
        {
            EnterGuard();
            return;
        }

        if (HoldingUp)
            SetState(FighterState.JumpStart, 40, loop: false);
        else if (HoldingDown)
            EnterCrouch();
        else if (HoldingForward)
            EnterWalk(forward: true);
        else if (HoldingBack)
            EnterWalk(forward: false);
        else
            EnterStand();
    }

    private void HandleAirControl()
    {
        if (!ControlEnabled || _airAttackUsed)
            return;

        if (TryStartSpecial(inAir: true))
            return;
        TryStartNormal(baseState: 600);
    }

    private void UpdateRun(Fighter opponent)
    {
        if (!ControlEnabled || !HoldingForward)
        {
            EnterStand();
            return;
        }

        if (HoldingUp)
        {
            SetState(FighterState.JumpStart, 40, loop: false);
            return;
        }

        if (TryStartThrow() || TryStartSpecial(inAir: false) || TryStartNormal(baseState: 200))
            return;

        VelX = Speed(_tuning.RunForward);
    }

    private void UpdateAttack()
    {
        // pressing light punch a tick before light kick starts a jab - let the throw take over
        if (ControlEnabled && StateTime <= 2 && ActiveState?.Number is 200 or 230 or 400 or 430 && TryStartThrow())
            return;

        // the same with a special: the second punch a tick late turns it into the enhanced version
        if (ControlEnabled && StateTime <= 2 && !MoveContact && TryUpgradeToEnhanced())
            return;

        // a normal that connected can be cancelled into a special
        if (MoveContact && ControlEnabled && !IsAirborne && ActiveState?.Number is >= 200 and < 500
            && TryStartSpecial(inAir: false))
            return;

        // air attacks hold their last frame until they land
        if (!AnimFinished || IsAirborne)
            return;

        if (ActiveState?.Type == 'C')
            SetState(FighterState.Crouch, 11);
        else
            SetState(FighterState.Stand, 0);
    }

    private void EnterStand()
    {
        if (State == FighterState.Crouch)
        {
            SetState(FighterState.Stand, HasAnim(12) ? 12 : 0, loop: false);
            return;
        }

        if (State != FighterState.Stand)
        {
            if (State == FighterState.Walk || State == FighterState.Run)
                VelX = Fix.Zero;
            SetState(FighterState.Stand, 0);
            return;
        }

        // turning / standing up / landing animations go back to the idle when they're done
        if (AnimNumber != 0 && AnimFinished)
            ChangeAnim(0);
    }

    private void EnterCrouch()
    {
        if (State != FighterState.Crouch)
        {
            VelX = Fix.Zero;
            SetState(FighterState.Crouch, HasAnim(10) ? 10 : 11, loop: false);
            return;
        }

        if (AnimNumber != 11 && AnimFinished)
            ChangeAnim(11);
    }

    private void EnterWalk(bool forward)
    {
        int anim = forward ? 20 : 21;
        if (State != FighterState.Walk || AnimNumber != anim)
            SetState(FighterState.Walk, anim);

        VelX = Speed(forward ? _tuning.WalkForward : _tuning.WalkBack);
    }

    private void EnterGuard()
    {
        int anim = HoldingDown ? 131 : 130;
        if (State != FighterState.Guard)
        {
            VelX = Fix.Zero;
            SetState(FighterState.Guard, anim);
        }
        else if (AnimNumber != anim)
        {
            ChangeAnim(anim);
        }
    }

    private void TakeOff()
    {
        int direction = HoldingForward ? 1 : HoldingBack ? -1 : 0;

        VelY = _tuning.JumpY;
        VelX = direction switch
        {
            > 0 => Speed(_tuning.JumpForwardX),
            < 0 => Speed(_tuning.JumpBackX),
            _ => Fix.Zero
        };

        _airAttackUsed = false;
        SetState(FighterState.Air, direction switch { > 0 => 42, < 0 => 43, _ => 41 });
    }

    // light punch + light kick together. Only fighters with a grab on their throw move can throw.
    private bool TryStartThrow()
    {
        if (!Commands.PressedTogether(InputButtons.X, InputButtons.A))
            return false;

        int number = HoldingBack && HasThrow(810) ? 810 : 800;
        if (!HasThrow(number))
            return false;

        VelX = Fix.Zero;
        StartMove(Character.States[number]);
        return true;
    }

    private bool HasThrow(int number) => Character.States.TryGetValue(number, out var state) && state.Grab != null;

    private bool TryStartNormal(int baseState)
    {
        // this tick's presses, plus any from the last few ticks that didn't get to start anything
        var pressed = Commands.Pressed | Commands.Buffered(CommandRecognizer.NormalBufferTicks);
        if (pressed == InputButtons.None)
            return false;

        // start = taunt (state 195), only on the ground
        if (baseState != 600 && (pressed & InputButtons.Start) != 0 && Character.States.TryGetValue(195, out var taunt))
        {
            StartMove(taunt);
            return true;
        }

        foreach (var (button, offset) in NormalButtons)
        {
            if ((pressed & button) != 0 && Character.States.TryGetValue(baseState + offset, out var state))
            {
                StartMove(state);
                return true;
            }
        }

        return false;
    }

    // Simple inputs: Forge + a direction does the special whose motion ends that way, no motion needed.
    // Set before the fight (it's a player's setting, so it never changes mid-match).
    public bool SimpleInputs { get; set; }

    private bool TryStartSpecial(bool inAir)
    {
        if (SimpleInputs && (Commands.Pressed & InputButtons.Forge) != 0 && TryStartSimpleSpecial(inAir))
            return true;

        foreach (var move in Character.SpecialMoves)
        {
            if (!CanUse(move, inAir) || !move.Commands.Any(Commands.Matches))
                continue;
            if (StartSpecial(move, inAir))
                return true;
        }

        return false;
    }

    // Meltdowns only in the window, and nothing else while it's open
    private bool CanUse(SpecialMove move, bool inAir) =>
        move.InAir == inAir && Power >= move.RequiredPower && Ki >= move.RequiredKi && move.IsMeltdown == MeltdownAllowed;

    // Forge + forward / back / down: the first free special whose motion ends that way.
    // Forge on its own (or up) is left to the normal Forge button: the best meter move, or the Meltdown.
    private bool TryStartSimpleSpecial(bool inAir)
    {
        int wanted = Direction switch
        {
            3 or 6 or 9 => 6,
            1 or 4 or 7 => 4,
            2 => 2,
            _ => 0
        };

        if (MeltdownAllowed)
        {
            var meltdown = Character.SpecialMoves.FirstOrDefault(m => m.IsMeltdown && m.InAir == inAir);
            return meltdown != null && StartSpecial(meltdown, inAir);
        }
        // Forge + up: the biggest ki attack the bar can pay for
        if (Direction == 8)
        {
            var ki = Character.SpecialMoves.Where(m => CanUse(m, inAir) && m.RequiredKi > 0)
                .OrderByDescending(m => m.RequiredKi).FirstOrDefault();
            return ki != null && StartSpecial(ki, inAir);
        }
        if (wanted == 0)
            return false;

        var move = Character.SpecialMoves.FirstOrDefault(m =>
            CanUse(m, inAir) && m.RequiredPower == 0 && m.RequiredKi == 0 && !m.IsEnhanced && m.StateNumber is not (100 or 105)
            && DirectionGroup(m.FinalDirection) == wanted);
        return move != null && StartSpecial(move, inAir);
    }

    private static int DirectionGroup(int direction) => direction switch
    {
        3 or 6 or 9 => 6,
        1 or 4 or 7 => 4,
        2 => 2,
        _ => 0
    };

    // A special just started from one button, and the second button of its enhanced version came a
    // tick or two later: swap to the enhanced one (if the meter can pay for it).
    private bool TryUpgradeToEnhanced()
    {
        if (Commands.Pressed == InputButtons.None || ActiveState == null)
            return false;

        int current = ActiveState.Number;
        bool startedBySpecial = Character.SpecialMoves.Any(m => m.StateNumber == current && !m.IsEnhanced);
        if (!startedBySpecial)
            return false;

        var enhanced = Character.SpecialMoves.FirstOrDefault(m =>
            m.IsEnhanced && CanUse(m, IsAirborne) && m.Commands.Any(Commands.Matches));
        return enhanced != null && StartSpecial(enhanced, IsAirborne);
    }

    private bool StartSpecial(SpecialMove move, bool inAir)
    {
        // the run (100) and hop back (105) are built in rather than being moves
        if (move.StateNumber == 100)
        {
            if (inAir) return false;
            VelX = Speed(_tuning.RunForward);
            SetState(FighterState.Run, HasAnim(100) ? 100 : 20);
            Commands.Consume();
            return true;
        }

        if (move.StateNumber == 105)
        {
            if (inAir) return false;
            VelX = Speed(_tuning.RunBackX);
            VelY = _tuning.RunBackY;
            _airAttackUsed = true;
            SetState(FighterState.Air, HasAnim(105) ? 105 : 43, loop: false);
            Commands.Consume();
            return true;
        }

        if (!Character.States.TryGetValue(move.StateNumber, out var state))
            return false;

        // one projectile on screen at a time - the input just doesn't come out until it's gone
        if (state.Projectile != null && ProjectileOut)
            return false;

        // "power" on a special says what it needs; the move takes it unless it has its own (negative) power
        if (move.RequiredPower > 0 && state.PowerAdd >= 0)
            AddPower(-move.RequiredPower);
        if (move.RequiredKi > 0)
            SetKi(Ki - move.RequiredKi);

        StartMove(state);
        return true;
    }

    private void StartMove(StateDefinition state)
    {
        SetState(FighterState.Attack, state.Anim ?? state.Number, loop: false);
        ActiveState = state;
        ActiveHitDef = null;
        _hitDefConnected = false;
        MoveContact = false;
        StartedMoveThisTick = true;

        if (state.VelSetX is float velX)
            VelX = Fix.FromFloat(velX) * Scale;
        if (state.VelSetY is float velY)
            VelY = Fix.FromFloat(velY) * Scale;

        GainPower(state.PowerAdd);
        StartAbilities(state);
        Commands.Consume();
        if (IsAirborne)
            _airAttackUsed = true;

        OnElementStarted(1);
    }

    // runs the HitDefs and PosAdd/VelSet steps tied to an animation element
    private void OnElementStarted(int element)
    {
        if (State != FighterState.Attack || ActiveState == null)
            return;

        if (ActiveState.Finish is { } finish && finish.Frame == element)
            PendingFinish = finish.Effect;

        if (ActiveState.Grab is { } grab && grab.Frame == element)
            PendingGrab = grab;

        if (ActiveState.Projectile is { } shot && shot.Frame == element)
            PendingProjectile = shot;

        foreach (var hitDef in ActiveState.HitDefs)
        {
            if (hitDef.ActivationElement == element)
            {
                ActiveHitDef = hitDef;
                _hitDefConnected = false;
            }
        }

        foreach (var step in ActiveState.Steps)
        {
            if (step.Element != element)
                continue;

            if (step.Kind == AnimElemStepKind.PosAdd)
            {
                X += Fix.FromFloat(step.X ?? 0) * Scale * Facing;
                Y += Fix.FromFloat(step.Y ?? 0) * Scale;
            }
            else
            {
                if (step.X is float x) VelX = Fix.FromFloat(x) * Scale;
                if (step.Y is float y) VelY = Fix.FromFloat(y) * Scale;
            }
        }
    }
}
