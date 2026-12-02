using CherryForge.Core.Cns;
using CherryForge.Core.Numerics;

namespace CherryForge.Core.Fight;

// Move abilities beyond plain attacks: timed buffs, counter stances and the super pause.
// The buff is part of the fighter's state, so it's in Save/Restore and the checksum too.
public sealed partial class Fighter
{
    private BuffDefinition? _buff;
    private int _buffTime;

    public bool IsBuffed => _buffTime > 0;
    public int BuffTimeLeft => _buffTime;

    // set when a move with a super pause starts; the Match picks it up straight away and freezes the fight
    internal int PendingSuperPause { get; set; }

    private int DamagePercent => IsBuffed ? _buff!.DamagePercent : 100;
    private int DefencePercent => IsBuffed ? _buff!.DefencePercent : 100;

    // movement across the screen, sped up while a speed buff is running
    private Fix Speed(Fix velocity) =>
        IsBuffed && _buff!.SpeedPercent != 100 ? velocity * _buff.SpeedPercent / 100 : velocity;

    private void StartAbilities(StateDefinition state)
    {
        if (state.Buff is { } buff)
        {
            _buff = buff;
            _buffTime = buff.Ticks;
        }

        if (state.SuperPause > 0)
            PendingSuperPause = state.SuperPause;
    }

    private void TickBuff()
    {
        if (_buffTime > 0)
            _buffTime--;
    }

    private void ClearAbilities()
    {
        _buff = null;
        _buffTime = 0;
        PendingSuperPause = 0;
    }

    // Hit during the counter window of a counter stance: skip the hit and go straight into the
    // counter strike. Both fighters freeze for the attacker's hit pause, so the counter reads clearly.
    private bool TryCounter(HitDefinition hit, int towardAttacker)
    {
        if (State != FighterState.Attack || ActiveState?.Counter is not { } counter)
            return false;

        int element = FrameIndex + 1;
        if (element < counter.FirstFrame || element > counter.LastFrame)
            return false;
        if (!Character.States.TryGetValue(counter.Move, out var strike))
            return false;

        Facing = towardAttacker;
        StartMove(strike);
        HitPause = hit.AttackerPause;
        return true;
    }
}
