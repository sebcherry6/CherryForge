using CherryForge.Core.Cns;
using CherryForge.Core.Numerics;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Fight;

// One match between two fighters on a stage: rounds, timer, hits, pushing, camera.
// Call Tick 60 times a second with both players' inputs. Nothing here draws anything -
// the game reads the state back out, and plays sounds/effects from Events.
public sealed partial class Match
{
    public const int RoundsToWin = 2;
    public const int RoundSeconds = 99;

    // how long the winner has to enter their Meltdown: 3 seconds
    public const int MeltdownWindow = 180;
    private const int TicksPerSecond = 60;

    private readonly List<MatchEvent> _events = new();
    private readonly StageBounds _bounds;
    private int _timerTicks;
    private bool _posesDone;

    // a super pause freezes everything - fighters, timer, round phases - for a moment
    private int _superPause;
    private int _superPauseOwner;

    // Meltdowns: pending = the winning KO happened and we're waiting for the loser to get up dazed;
    // started = the winner entered it; the finish effect and when it landed come from the move itself
    // Combat Lab: how long both fighters have been neutral, to refill health after a combo
    private int _calmTicks;

    // Combat Lab: keep both meters full (changed from the training menu)
    public bool FullMeters { get; set; }

    private bool _meltdownPending;
    private bool _meltdownStarted;
    private string? _finishEffect;
    private int _finishTime;

    public StageDefinition Stage { get; }
    public MatchRules Rules { get; }
    public Fighter P1 { get; }
    public Fighter P2 { get; }

    // both of them, for the loops that run every tick (a rollback can run a lot of ticks in one frame, so
    // they don't allocate a fresh array each time)
    private readonly Fighter[] _both;

    public MatchPhase Phase { get; private set; }
    public int PhaseTime { get; private set; }
    public int RoundNumber { get; private set; }
    public int P1Wins { get; private set; }
    public int P2Wins { get; private set; }
    public int TimeLeft { get; private set; } = RoundSeconds;

    // centre of the screen in stage coordinates
    public Fix CameraX { get; private set; }
    public Fix CameraY { get; private set; }

    public Fighter? RoundWinner { get; private set; }
    public bool RoundWasDraw { get; private set; }
    public bool RoundEndedOnTime { get; private set; }
    public Fighter? MatchWinner { get; private set; }

    public IReadOnlyList<MatchEvent> Events => _events;

    // while above 0 the fight is frozen by a super pause, started by SuperPauseOwner
    public int SuperPauseTime => _superPause;
    public Fighter? SuperPauseOwner => _superPause > 0 ? FighterFor(_superPauseOwner) : null;

    // the loser during a Meltdown, and what's happening to them
    public Fighter? MeltdownVictim => Phase == MatchPhase.Meltdown && RoundWinner != null ? Other(RoundWinner) : null;
    public bool StrikeWhileHot => Phase == MatchPhase.Meltdown && !_meltdownStarted && _finishEffect == null && PhaseTime < MeltdownWindow;
    public int MeltdownTimeLeft => StrikeWhileHot ? MeltdownWindow - PhaseTime : 0;
    public string? FinishEffect => _finishEffect;
    public int TicksSinceFinish => _finishEffect == null ? 0 : PhaseTime - _finishTime;

    public Match(StageDefinition stage, Fighter p1, Fighter p2, MatchRules? rules = null)
    {
        Stage = stage;
        Rules = rules ?? MatchRules.Versus;
        _bounds = StageBounds.From(stage);
        P1 = p1;
        P2 = p2;
        _both = new[] { p1, p2 };
        StartRound();
    }

    public void Tick(FighterInput p1Input, FighterInput p2Input)
    {
        _events.Clear();

        // frozen: nothing moves and the clock stops, but inputs still go into the command buffers
        // so the defender can have a reversal ready the moment it ends
        if (_superPause > 0)
        {
            _superPause--;
            P1.BufferInput(p1Input);
            P2.BufferInput(p2Input);
            return;
        }

        // a Heartfire or Meltdown sequence: the Match drives both fighters until it's over
        if (_cinematicOwner != 0)
        {
            UpdateCinematic();
            return;
        }

        PhaseTime++;

        bool control = Phase is MatchPhase.FightCall or MatchPhase.Fighting;
        P1.ControlEnabled = control && !P1.IsKnockedOut;
        P2.ControlEnabled = control && !P2.IsKnockedOut;
        P1.MeltdownAllowed = false;
        P2.MeltdownAllowed = false;

        // the Meltdown window: only the winner moves, and only their Meltdown can start
        if (Phase == MatchPhase.Meltdown && RoundWinner != null)
        {
            RoundWinner.ControlEnabled = StrikeWhileHot || RoundWinner.State == FighterState.Attack;
            RoundWinner.MeltdownAllowed = StrikeWhileHot;
            Other(RoundWinner).ControlEnabled = false;
        }

        bool p1WasHot = P1.Overheated, p2WasHot = P2.Overheated;
        UpdateProjectileFlags();

        Step(P1, p1Input, P2);
        Step(P2, p2Input, P1);

        if (Phase is MatchPhase.FightCall or MatchPhase.Fighting)
            ResolveHits();
        UpdateThrow();
        UpdateProjectiles();

        // a Heartfire just landed: nothing else happens this tick, the sequence takes over from the next
        if (_cinematicOwner != 0)
        {
            UpdateCamera();
            return;
        }

        if (!p1WasHot && P1.Overheated)
            _events.Add(new MatchEvent(MatchEventKind.Overheat, P1.X.ToFloat(), P1.Y.ToFloat()));
        if (!p2WasHot && P2.Overheated)
            _events.Add(new MatchEvent(MatchEventKind.Overheat, P2.X.ToFloat(), P2.Y.ToFloat()));

        if (Rules.Training)
            UpdateTraining();

        AutoTurn(P1, P2);
        AutoTurn(P2, P1);
        SeparateFighters();
        UpdateCamera();
        KeepOnScreen();

        UpdatePhase();
    }

    // ---- rollback support -------------------------------------------------

    public MatchSnapshot Save() => new()
    {
        Phase = Phase,
        PhaseTime = PhaseTime,
        RoundNumber = RoundNumber,
        P1Wins = P1Wins,
        P2Wins = P2Wins,
        TimeLeft = TimeLeft,
        TimerTicks = _timerTicks,
        PosesDone = _posesDone,
        CameraX = CameraX,
        CameraY = CameraY,
        RoundWinner = PlayerNumberOf(RoundWinner),
        MatchWinner = PlayerNumberOf(MatchWinner),
        RoundWasDraw = RoundWasDraw,
        RoundEndedOnTime = RoundEndedOnTime,
        MeltdownPending = _meltdownPending,
        CalmTicks = _calmTicks,
        MeltdownStarted = _meltdownStarted,
        FinishEffect = _finishEffect,
        FinishTime = _finishTime,
        SuperPause = _superPause,
        SuperPauseOwner = _superPauseOwner,
        ThrowOwner = _throwOwner,
        ThrowTicks = _throwTicks,
        Grab = _grab,
        CinematicOwner = _cinematicOwner,
        CinematicMove = _cinematicMove,
        CinematicBeat = _cinematicBeat,
        CinematicTick = _cinematicTick,
        CinematicFreeze = _cinematicFreeze,
        AttackerTargetX = _attackerTargetX,
        VictimTargetX = _victimTargetX,
        Projectiles = _projectiles.Select(p => p.Save()).ToList(),
        P1 = P1.Save(),
        P2 = P2.Save()
    };

    // puts the whole match back exactly as it was when the snapshot was taken
    public void Restore(MatchSnapshot s)
    {
        Phase = s.Phase;
        PhaseTime = s.PhaseTime;
        RoundNumber = s.RoundNumber;
        P1Wins = s.P1Wins;
        P2Wins = s.P2Wins;
        TimeLeft = s.TimeLeft;
        _timerTicks = s.TimerTicks;
        _posesDone = s.PosesDone;
        CameraX = s.CameraX;
        CameraY = s.CameraY;
        RoundWinner = FighterFor(s.RoundWinner);
        MatchWinner = FighterFor(s.MatchWinner);
        RoundWasDraw = s.RoundWasDraw;
        RoundEndedOnTime = s.RoundEndedOnTime;
        _meltdownPending = s.MeltdownPending;
        _calmTicks = s.CalmTicks;
        _meltdownStarted = s.MeltdownStarted;
        _finishEffect = s.FinishEffect;
        _finishTime = s.FinishTime;
        _superPause = s.SuperPause;
        _superPauseOwner = s.SuperPauseOwner;
        _throwOwner = s.ThrowOwner;
        _throwTicks = s.ThrowTicks;
        _grab = s.Grab;
        _cinematicOwner = s.CinematicOwner;
        _cinematicMove = s.CinematicMove;
        _cinematicBeat = s.CinematicBeat;
        _cinematicTick = s.CinematicTick;
        _cinematicFreeze = s.CinematicFreeze;
        _attackerTargetX = s.AttackerTargetX;
        _victimTargetX = s.VictimTargetX;
        P1.Restore(s.P1);
        P2.Restore(s.P2);
        _projectiles.Clear();
        _projectiles.AddRange(s.Projectiles.Select(p => Projectile.Restore(p, FighterFor(p.Owner)!)));
        _events.Clear();
    }

    // a fingerprint of the whole fight - both players compare these to catch a desync
    public uint Checksum()
    {
        var hash = new StateHash();
        hash.Add((int)Phase);
        hash.Add(PhaseTime);
        hash.Add(RoundNumber);
        hash.Add(P1Wins);
        hash.Add(P2Wins);
        hash.Add(TimeLeft);
        hash.Add(_timerTicks);
        hash.Add(CameraX.Raw);
        hash.Add(CameraY.Raw);
        hash.Add(_superPause);
        hash.Add(_superPauseOwner);
        hash.Add(_meltdownPending);
        hash.Add(_calmTicks);
        hash.Add(_throwOwner);
        hash.Add(_throwTicks);
        hash.Add(_cinematicOwner);
        hash.Add(_cinematicMove);
        hash.Add(_cinematicBeat);
        hash.Add(_cinematicTick);
        hash.Add(_cinematicFreeze);
        hash.Add(_attackerTargetX.Raw);
        hash.Add(_victimTargetX.Raw);
        hash.Add(_projectiles.Count);
        foreach (var projectile in _projectiles)
            projectile.AddTo(ref hash);
        hash.Add(_meltdownStarted);
        hash.Add(_finishTime);
        // string.GetHashCode changes every run, so hash the letters themselves
        foreach (char c in _finishEffect ?? "")
            hash.Add(c);
        P1.AddTo(ref hash);
        P2.AddTo(ref hash);
        return hash.Value;
    }

    private int PlayerNumberOf(Fighter? fighter) => fighter == P1 ? 1 : fighter == P2 ? 2 : 0;

    private Fighter? FighterFor(int playerNumber) => playerNumber switch
    {
        1 => P1,
        2 => P2,
        _ => null
    };

    // ---- one tick ------------------------------------------------------------

    private void Step(Fighter fighter, FighterInput input, Fighter opponent)
    {
        if (fighter.HitPause > 0)
        {
            fighter.HitPause--;
            fighter.BufferInput(input);
            return;
        }

        fighter.Update(input, opponent);

        if (fighter.StartedMoveThisTick)
            _events.Add(new MatchEvent(MatchEventKind.Swing, fighter.X.ToFloat(), fighter.Y.ToFloat()));
        StartSuperPause(fighter);
        if (fighter.IsCharging && fighter.StateTime == 0)
            _events.Add(new MatchEvent(MatchEventKind.KiCharge, fighter.X.ToFloat(), fighter.Y.ToFloat()));
        CheckMeltdown(fighter);
        CheckGrab(fighter);
        FireProjectile(fighter);
        if (fighter.Landed)
            _events.Add(new MatchEvent(MatchEventKind.FloorImpact, fighter.X.ToFloat(), fighter.Y.ToFloat()));
    }

    // the winner started their Meltdown: put them the right distance in front of the loser.
    // Then watch for the killing blow.
    private void CheckMeltdown(Fighter fighter)
    {
        if (Phase != MatchPhase.Meltdown || fighter != RoundWinner)
            return;

        if (fighter.StartedMoveThisTick && fighter.ActiveState?.Finish is { } finish && !_meltdownStarted)
        {
            _meltdownStarted = true;
            var victim = Other(fighter);
            fighter.PlaceAt(victim.X - (Fix)(finish.Range * fighter.Facing) * fighter.Scale);
        }

        // a Meltdown with a cinematic: the move gets a tick to wind up, then its sequence takes over
        if (_meltdownStarted && _finishEffect == null && fighter.State == FighterState.Attack && fighter.StateTime >= 2
            && fighter.ActiveState is { Cinematic: not null } sequence)
        {
            StartCinematic(fighter, sequence);
            return;
        }

        if (fighter.PendingFinish is { } effect)
        {
            fighter.PendingFinish = null;
            _finishEffect = effect;
            _finishTime = PhaseTime;
            _events.Add(new MatchEvent(MatchEventKind.MeltdownFinish, Other(fighter).X.ToFloat(), Other(fighter).Y.ToFloat()));
        }
    }

    private void ResolveHits()
    {
        // collect first, then apply - so a trade (both hitting on the same tick) works both ways
        var contacts = new List<(Fighter Attacker, Fighter Defender, HitDefinition Hit, Fix X, Fix Y)>();
        FindContact(P1, P2, contacts);
        FindContact(P2, P1, contacts);

        foreach (var (attacker, defender, hit, x, y) in contacts)
        {
            var outcome = defender.ReceiveHit(attacker, hit);
            if (outcome == HitOutcome.Missed)
                continue;

            attacker.OnHitConnected(hit);

            if (outcome == HitOutcome.Hit && attacker.ActiveState is { Cinematic: not null } move)
            {
                StartCinematic(attacker, move);
                return;
            }

            if (outcome == HitOutcome.Countered)
            {
                _events.Add(new MatchEvent(MatchEventKind.Counter, x.ToFloat(), y.ToFloat()));
                StartSuperPause(defender); // in case the counter strike has one
                continue;
            }

            var kind = outcome == HitOutcome.Armoured ? MatchEventKind.Armour
                : outcome == HitOutcome.Guarded ? MatchEventKind.Guard
                : hit.Damage >= 50 || defender.State == FighterState.Fall ? MatchEventKind.HeavyHit
                : MatchEventKind.Hit;
            _events.Add(new MatchEvent(kind, x.ToFloat(), y.ToFloat()));
        }
    }

    private void StartSuperPause(Fighter fighter)
    {
        if (fighter.PendingSuperPause <= 0)
            return;

        _superPause = fighter.PendingSuperPause;
        _superPauseOwner = fighter == P1 ? 1 : 2;
        fighter.PendingSuperPause = 0;
        _events.Add(new MatchEvent(MatchEventKind.SuperPause, fighter.X.ToFloat(), fighter.Y.ToFloat()));
    }

    private static void FindContact(Fighter attacker, Fighter defender,
        List<(Fighter, Fighter, HitDefinition, Fix, Fix)> contacts)
    {
        if (!attacker.CanHit || attacker.ActiveHitDef is not HitDefinition hit)
            return;

        foreach (var attackBox in attacker.AttackBoxes())
        {
            foreach (var hurtBox in defender.HurtBoxes())
            {
                if (!attackBox.Intersects(hurtBox))
                    continue;

                var (x, y) = attackBox.OverlapCentre(hurtBox);
                contacts.Add((attacker, defender, hit, x, y));
                return;
            }
        }
    }

    private static void AutoTurn(Fighter fighter, Fighter opponent)
    {
        var dx = opponent.X - fighter.X;
        if (Fix.Abs(dx) > Fix.One && Fix.Sign(dx) != fighter.Facing && fighter.CanTurn)
            fighter.TurnAround();
    }

    // fighters can't stand inside each other - push them apart by half the overlap each
    private void SeparateFighters()
    {
        var overlap = BodyOverlap();
        if (overlap <= Fix.Zero)
            return;

        var (left, right) = LeftAndRight();
        left.Nudge(-overlap * Fix.Half);
        right.Nudge(overlap * Fix.Half);
    }

    private Fix BodyOverlap()
    {
        // lying down or flying through the air - let them pass
        if (P1.State is FighterState.Fall or FighterState.Down || P2.State is FighterState.Fall or FighterState.Down)
            return Fix.Zero;

        // one is jumping over the other
        if (Fix.Abs(P1.Y - P2.Y) >= Fix.Min(P1.BodyHeight, P2.BodyHeight))
            return Fix.Zero;

        var a = P1.BodySpan();
        var b = P2.BodySpan();
        return Fix.Min(a.Right, b.Right) - Fix.Max(a.Left, b.Left);
    }

    private (Fighter Left, Fighter Right) LeftAndRight()
    {
        if (P1.X != P2.X)
            return P1.X < P2.X ? (P1, P2) : (P2, P1);
        return P1.Facing > 0 ? (P1, P2) : (P2, P1);
    }

    private void UpdateCamera()
    {
        CameraX = Fix.Clamp((P1.X + P2.X) * Fix.Half, _bounds.CameraLeft, _bounds.CameraRight);
        CameraY = Fix.Clamp(Fix.Min(P1.Y, P2.Y) * _bounds.VerticalFollow, Fix.Min(Fix.Zero, _bounds.CameraHigh), Fix.Zero);
    }

    private void KeepOnScreen()
    {
        Fix halfWidth = Stage.LocalWidth / 2;
        var min = Fix.Max(_bounds.Left, CameraX - halfWidth + _bounds.ScreenLeft);
        var max = Fix.Min(_bounds.Right, CameraX + halfWidth - _bounds.ScreenRight);

        P1.ClampX(min, max);
        P2.ClampX(min, max);

        foreach (var fighter in _both)
        {
            if (fighter.TryWallBounce(min, max))
                _events.Add(new MatchEvent(MatchEventKind.WallBounce, fighter.X.ToFloat(), (fighter.Y - 40).ToFloat()));
        }

        // if one of them is pinned against the edge, the other one takes the whole push
        var overlap = BodyOverlap();
        if (overlap > Fix.Zero)
        {
            var (left, right) = LeftAndRight();
            if (left.X <= min)
                right.Nudge(overlap);
            else
                left.Nudge(-overlap);

            P1.ClampX(min, max);
            P2.ClampX(min, max);
        }
    }

    private void UpdatePhase()
    {
        switch (Phase)
        {
            case MatchPhase.Intro:
                bool introsDone = P1.State != FighterState.Intro && P2.State != FighterState.Intro;
                if ((introsDone && PhaseTime > 20) || PhaseTime > 300)
                    SetPhase(MatchPhase.RoundCall);
                break;

            case MatchPhase.RoundCall:
                if (PhaseTime > 70)
                    SetPhase(MatchPhase.FightCall);
                break;

            case MatchPhase.FightCall:
                if (PhaseTime > 45)
                    SetPhase(MatchPhase.Fighting);
                UpdateFighting();
                break;

            case MatchPhase.Fighting:
                UpdateFighting();
                break;

            case MatchPhase.RoundOver:
                UpdateRoundOver();
                break;

            case MatchPhase.Meltdown:
                UpdateMeltdown();
                break;
        }
    }

    private void UpdateTraining()
    {
        foreach (var fighter in _both)
        {
            if (fighter.IsKnockedOut)
                fighter.Revive();
            if (FullMeters)
            {
                fighter.SetPower(fighter.MaxPower);
                fighter.SetKi(Fighter.MaxKi);
            }
        }

        // once both have been free for a moment, top their health back up
        _calmTicks = P1.IsNeutral && P2.IsNeutral ? _calmTicks + 1 : 0;
        if (_calmTicks == 45)
        {
            P1.SetLife(P1.MaxLife);
            P2.SetLife(P2.MaxLife);
            P1.ClearOverheat();
            P2.ClearOverheat();
        }
    }

    private void UpdateFighting()
    {
        // no clock and no losing in the Combat Lab
        if (Rules.Training)
            return;

        if (P1.IsKnockedOut || P2.IsKnockedOut)
        {
            EndRound(onTime: false);
            return;
        }

        if (Phase != MatchPhase.Fighting)
            return;

        _timerTicks++;
        if (_timerTicks % TicksPerSecond == 0 && TimeLeft > 0)
            TimeLeft--;

        if (TimeLeft == 0)
            EndRound(onTime: true);
    }

    private void EndRound(bool onTime)
    {
        RoundEndedOnTime = onTime;

        if (onTime)
        {
            // compare life as a share of max life, cross-multiplied to stay in whole numbers
            long p1Share = (long)P1.Life * P2.MaxLife;
            long p2Share = (long)P2.Life * P1.MaxLife;
            RoundWinner = p1Share > p2Share ? P1 : p2Share > p1Share ? P2 : null;
        }
        else
        {
            RoundWinner = P1.IsKnockedOut && P2.IsKnockedOut ? null : P1.IsKnockedOut ? P2 : P1;

            // freeze for a moment on the KO hit
            P1.HitPause += 25;
            P2.HitPause += 25;
            var loser = RoundWinner == P1 ? P2 : P1;
            _events.Add(new MatchEvent(MatchEventKind.KnockOut, loser.X.ToFloat(), loser.Y.ToFloat()));
        }

        // a draw counts as a win for both, like MUGEN, so a match always ends
        RoundWasDraw = RoundWinner == null;
        if (RoundWinner != P2) P1Wins++;
        if (RoundWinner != P1) P2Wins++;

        // the winning KO of the match, by a fighter who has a Meltdown: the loser gets back up for it
        _meltdownPending = !onTime && RoundWinner != null
            && Rules.AllowMeltdown
            && (RoundWinner == P1 ? P1Wins : P2Wins) >= Rules.RoundsToWin
            && RoundWinner.Character.SpecialMoves.Any(m => m.IsMeltdown);

        _posesDone = false;
        SetPhase(MatchPhase.RoundOver);
    }

    private void UpdateRoundOver()
    {
        // wait for the KO to play out (loser on the floor, winner back on their feet), then stand the loser up
        if (_meltdownPending)
        {
            var winner = RoundWinner!;
            var loser = Other(winner);
            bool settled = loser.State == FighterState.Down && winner.IsReadyForPose;
            if (PhaseTime > 60 && (settled || PhaseTime > 200))
            {
                _meltdownPending = false;
                loser.Daze(winner.X > loser.X ? 1 : -1);
                SetPhase(MatchPhase.Meltdown);
            }
            return;
        }

        if (!_posesDone && PhaseTime > 80)
        {
            var winner = RoundWinner;
            bool ready = winner == null || winner.IsReadyForPose;
            if (ready || PhaseTime > 180)
            {
                winner?.Celebrate();
                if (RoundEndedOnTime)
                {
                    if (winner != P1) P1.LoseOnTime();
                    if (winner != P2) P2.LoseOnTime();
                }
                _posesDone = true;
            }
        }

        if (PhaseTime < 240)
            return;

        if (P1Wins >= Rules.RoundsToWin || P2Wins >= Rules.RoundsToWin)
        {
            MatchWinner = P1Wins > P2Wins ? P1 : P2Wins > P1Wins ? P2 : null;
            SetPhase(MatchPhase.MatchOver);
        }
        else
        {
            StartRound();
        }
    }

    // after the window: the Meltdown lands and plays out, or time runs out and the loser drops
    private void UpdateMeltdown()
    {
        var winner = RoundWinner!;
        var loser = Other(winner);
        if (_cinematicOwner != 0)
            return;

        if (_finishEffect != null)
        {
            int since = PhaseTime - _finishTime;
            if (since == 150)
                winner.Celebrate();
            if (since >= 270)
                FinishMatch(winner);
            return;
        }

        if (_meltdownStarted)
        {
            // a Meltdown move without a finish frame - treat the end of the move as the finish
            if (winner.State != FighterState.Attack)
            {
                _finishEffect = "";
                _finishTime = PhaseTime;
                loser.Collapse();
            }
            return;
        }

        if (PhaseTime == MeltdownWindow)
            loser.Collapse();
        if (PhaseTime == MeltdownWindow + 60)
            winner.Celebrate();
        if (PhaseTime >= MeltdownWindow + 180)
            FinishMatch(winner);
    }

    private void FinishMatch(Fighter winner)
    {
        MatchWinner = winner;
        SetPhase(MatchPhase.MatchOver);
    }

    private Fighter Other(Fighter fighter) => fighter == P1 ? P2 : P1;

    private void StartRound()
    {
        RoundNumber++;
        TimeLeft = RoundSeconds;
        _timerTicks = 0;
        RoundWinner = null;
        RoundWasDraw = false;
        RoundEndedOnTime = false;
        CameraX = Fix.Zero;
        CameraY = Fix.Zero;
        _cinematicOwner = 0;
        _cinematicBeat = 0;
        _cinematicTick = 0;
        _cinematicFreeze = 0;
        _superPause = 0;
        EndThrow();
        _projectiles.Clear();
        _meltdownPending = false;
        _meltdownStarted = false;
        _finishEffect = null;
        _finishTime = 0;

        // intros only play before the first round
        bool firstRound = RoundNumber == 1;
        bool intros = firstRound && Rules.PlayIntros;
        P1.ResetForRound(_bounds.P1Start, 1, playIntro: intros);
        P2.ResetForRound(_bounds.P2Start, -1, playIntro: intros);
        if (firstRound && Rules.P1StartLife is int life)
            P1.SetLife(life);
        SetPhase(intros ? MatchPhase.Intro : MatchPhase.RoundCall);
    }

    private void SetPhase(MatchPhase phase)
    {
        Phase = phase;
        PhaseTime = 0;

        if (phase == MatchPhase.RoundCall)
            _events.Add(new MatchEvent(MatchEventKind.RoundCall, 0, 0));
        else if (phase == MatchPhase.FightCall)
            _events.Add(new MatchEvent(MatchEventKind.Fight, 0, 0));
        else if (phase == MatchPhase.Meltdown)
            _events.Add(new MatchEvent(MatchEventKind.StrikeWhileHot, 0, 0));
    }
}
