namespace CherryForge.Core.Fight;

// The numbers the Combat Lab shows for a move, in ticks (frames, at 60 a second):
//   Startup  - the frame its hit first becomes active (3 = it can hit on its 3rd frame)
//   Active   - how many frames it can hit for
//   Recovery - frames after that before the fighter can act again
//   Advantage - after it hits or is blocked: how many frames sooner the attacker can act than the
//               defender (+ = your turn, - = theirs). Null if it missed or knocked them down.
public sealed record FrameData(int Move, int Startup, int Active, int Recovery, int? Advantage, bool Blocked, bool KnockedDown);

// Watches P1 (the player) against P2 (the dummy), one tick at a time, and works out the frame data of
// each move and the damage of each combo. Call Observe after every Match.Tick.
//
// Startup, active and recovery come from the attacker's own state clock (StateTime), which stands still
// during hit pause - so a move has the same numbers whether it hits, gets blocked or whiffs.
// Advantage is measured in real ticks, because both fighters freeze for the hit pause anyway.
public sealed class FrameDataTracker
{
    private long _tick;
    private int _p2LifeBefore = -1;

    // the move being timed
    private object? _move;
    private int _moveNumber, _moveTime = -1, _firstActive = -1, _lastActive = -1;
    private long _end = -1, _defenderFree = -1;
    private bool _timing, _contact, _blocked, _knockedDown;

    public FrameData? Last { get; private set; }

    public int ComboHits { get; private set; }
    public int ComboDamage { get; private set; }
    public int LastComboHits { get; private set; }
    public int LastComboDamage { get; private set; }

    public void Observe(Match match)
    {
        _tick++;
        var attacker = match.P1;
        var defender = match.P2;
        if (_p2LifeBefore < 0)
            _p2LifeBefore = defender.Life;

        // a new move: P1 went into one, cancelled into another, or chained the same one again
        // (the state clock going backwards means it restarted)
        var current = attacker.State == FighterState.Attack ? attacker.ActiveState : null;
        if (current != null && (!ReferenceEquals(current, _move) || attacker.StateTime < _moveTime))
            StartTiming(current.Number);
        _move = current;

        if (_timing && _end < 0)
        {
            if (current != null)
            {
                _moveTime = attacker.StateTime;
                if (attacker.ActiveHitDef != null && attacker.AttackBoxes().Any())
                {
                    if (_firstActive < 0)
                        _firstActive = _moveTime;
                    _lastActive = _moveTime;
                }
            }
            else
            {
                _end = _tick;
            }
        }

        bool landed = false;
        foreach (var e in match.Events)
        {
            if (e.Kind is MatchEventKind.Hit or MatchEventKind.HeavyHit or MatchEventKind.Guard)
            {
                _contact = true;
                _blocked = e.Kind == MatchEventKind.Guard;
                _defenderFree = -1;
            }
            if (e.Kind is MatchEventKind.Hit or MatchEventKind.HeavyHit)
                landed = true;
        }

        // combo: every hit on the dummy until it gets free again
        int damage = _p2LifeBefore - defender.Life;
        if (landed && damage > 0)
        {
            ComboHits++;
            ComboDamage += damage;
        }
        _p2LifeBefore = defender.Life;

        if (_timing && _contact && defender.State is FighterState.Fall or FighterState.Down)
            _knockedDown = true;

        if (defender.IsNeutral)
        {
            if (_contact && _defenderFree < 0)
                _defenderFree = _tick;
            if (ComboHits > 0)
            {
                LastComboHits = ComboHits;
                LastComboDamage = ComboDamage;
                ComboHits = 0;
                ComboDamage = 0;
            }
        }

        // done once the attacker can act again and, if it connected, the defender has too
        if (_timing && _end >= 0 && (!_contact || _defenderFree >= 0 || _knockedDown))
            Finish();
    }

    private void StartTiming(int moveNumber)
    {
        _timing = true;
        _moveNumber = moveNumber;
        _moveTime = 0;
        _firstActive = _lastActive = -1;
        _end = _defenderFree = -1;
        _contact = _blocked = _knockedDown = false;
    }

    private void Finish()
    {
        // StateTime is 0 on a move's first frame, so frame N of the move has StateTime N-1
        int total = _moveTime + 1;
        int startup = _firstActive >= 0 ? _firstActive + 1 : 0;
        int active = _firstActive >= 0 ? _lastActive - _firstActive + 1 : 0;
        int recovery = _firstActive >= 0 ? total - (_lastActive + 1) : total;
        int? advantage = _contact && !_knockedDown && _defenderFree >= 0 ? (int)(_defenderFree - _end) : null;

        Last = new FrameData(_moveNumber, startup, active, recovery, advantage, _blocked, _knockedDown);
        _timing = false;
    }
}
