using CherryForge.Core.Numerics;

namespace CherryForge.Core.Fight;

// Ki: the second bar, under the Forge Meter. Fighting doesn't fill it - you have to stop and power up
// (hold Forge + down on the ground), wide open while you do it. It pays for ki blasts and beams.
// Part of the fighter's state, so it's in Save/Restore and the checksum.
public sealed partial class Fighter
{
    public const int KiPerBar = 1000;
    public const int MaxKi = 4 * KiPerBar;
    public const int StartingKi = KiPerBar;

    // a full bar from empty in a bit under four seconds
    public const int ChargeRate = 18;

    public int Ki { get; private set; } = StartingKi;
    public bool IsCharging => State == FighterState.Charge;

    internal void SetKi(int ki) => Ki = Math.Clamp(ki, 0, MaxKi);

    private bool WantsToCharge =>
        _input.IsHeld(InputButtons.Forge) && HoldingDown && !IsAirborne && !MeltdownAllowed;

    // Forge + down on the ground starts powering up instead of firing a Forge move. With simple inputs,
    // tapping Forge + down is still the down special - keep holding them and the fighter powers up after it.
    private bool TryStartCharge()
    {
        if (!ControlEnabled || !WantsToCharge)
            return false;
        if (SimpleInputs && (Commands.Pressed & InputButtons.Forge) != 0)
            return false;

        VelX = Fix.Zero;
        SetState(FighterState.Charge, HasAnim(197) ? 197 : 11);
        Commands.Consume();
        return true;
    }

    private void UpdateCharge()
    {
        if (!ControlEnabled || !WantsToCharge)
        {
            SetState(HoldingDown ? FighterState.Crouch : FighterState.Stand, HoldingDown ? 11 : 0);
            return;
        }

        SetKi(Ki + ChargeRate);
    }
}
