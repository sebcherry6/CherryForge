using CherryForge.Core.Numerics;

namespace CherryForge.Core.Fight;

// Ki: the one meter, four bars, under the life bar. Landing hits, taking them and blocking build it;
// powering up (hold Forge + down on the ground) builds it faster, but you're wide open while you do it.
// It pays for everything: an EX special, a ki blast or a Forge Art costs a bar, a ki beam two, a Heartfire
// three. It's stored as Power (in Save/Restore and the checksum) - Ki is the same number, read as bars.
// A fight starts with one bar; between rounds you keep what you had, never less than one.
public sealed partial class Fighter
{
    public const int KiPerBar = 1000;
    public const int MaxKi = 4 * KiPerBar;
    public const int StartingKi = KiPerBar;

    // a bar in a bit under two seconds of standing there powering up
    public const int ChargeRate = 10;

    public int Ki => Power;
    public bool IsCharging => State == FighterState.Charge;

    internal void SetKi(int ki) => SetPower(ki);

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
