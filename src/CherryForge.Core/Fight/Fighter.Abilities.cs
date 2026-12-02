using CherryForge.Core.Cmd;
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

    // The meter move the Forge button would fire right now: the first Forge special in priority order
    // (Heartfire before Forge Art) that the meter can pay for. The HUD lights up when there is one.
    public SpecialMove? ReadyForgeMove =>
        Character.SpecialMoves.FirstOrDefault(m => !m.InAir && m.RequiredPower > 0 && Power >= m.RequiredPower
                                                   && m.Commands.Any(c => c.UsesForge));

    // set when a move with a super pause starts; the Match picks it up straight away and freezes the fight
    internal int PendingSuperPause { get; set; }

    private int DamagePercent => IsBuffed ? _buff!.DamagePercent : 100;

    // ---- Overheat --------------------------------------------------------------------------
    // The comeback rule: drop below 30% health and you overheat until the round ends -
    // 15% more damage and half as much again meter from everything. It only happens once a round.

    public const int OverheatBelowPercent = 30;
    public bool Overheated { get; private set; }

    private int OverheatPercent => Overheated ? 115 : 100;

    private void CheckOverheat()
    {
        if (!Overheated && !IsKnockedOut && Life > 0 && Life * 100 < MaxLife * OverheatBelowPercent)
            Overheated = true;
    }

    // the Combat Lab cools you down when it refills your health
    internal void ClearOverheat() => Overheated = false;

    // meter earned from fighting (not spent): more of it while overheated
    internal void GainPower(int amount) => AddPower(Overheated && amount > 0 ? amount * 3 / 2 : amount);
    private int DefencePercent => IsBuffed ? _buff!.DefencePercent : 100;

    // movement across the screen, sped up while a speed buff is running
    private Fix Speed(Fix velocity) =>
        IsBuffed && _buff!.SpeedPercent != 100 ? velocity * _buff.SpeedPercent / 100 : velocity;

    // the Match switches this on for the winner while the Meltdown window is open
    internal bool MeltdownAllowed { get; set; }

    // set on the frame a Meltdown's killing blow lands (the effect's name); the Match picks it up
    internal string? PendingFinish { get; set; }

    // the loser gets back up, swaying, facing the winner
    internal void Daze(int facing)
    {
        Y = Fix.Zero;
        VelX = Fix.Zero;
        VelY = Fix.Zero;
        Facing = facing;
        SetState(FighterState.Dazed, HasAnim(5300) ? 5300 : 0);
    }

    // nobody finished them off - they just drop
    internal void Collapse()
    {
        VelX = Fix.Zero;
        VelY = -2;
        SetState(FighterState.Fall, HasAnim(5050) ? 5050 : 5000);
    }

    internal void PlaceAt(Fix x) => X = x;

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
        PendingFinish = null;
        MeltdownAllowed = false;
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
