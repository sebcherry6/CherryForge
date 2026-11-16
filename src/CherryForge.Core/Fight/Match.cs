using CherryForge.Core.Cns;
using CherryForge.Core.Stages;

namespace CherryForge.Core.Fight;

// One match between two fighters on a stage: rounds, timer, hits, pushing, camera.
// Call Tick 60 times a second with both players' inputs. Nothing here draws anything -
// the game reads the state back out, and plays sounds/effects from Events.
public sealed class Match
{
    public const int RoundsToWin = 2;
    public const int RoundSeconds = 99;
    private const int TicksPerSecond = 60;

    private readonly List<MatchEvent> _events = new();
    private int _timerTicks;
    private bool _posesDone;

    public StageDefinition Stage { get; }
    public Fighter P1 { get; }
    public Fighter P2 { get; }

    public MatchPhase Phase { get; private set; }
    public int PhaseTime { get; private set; }
    public int RoundNumber { get; private set; }
    public int P1Wins { get; private set; }
    public int P2Wins { get; private set; }
    public int TimeLeft { get; private set; } = RoundSeconds;

    // centre of the screen in stage coordinates
    public float CameraX { get; private set; }
    public float CameraY { get; private set; }

    public Fighter? RoundWinner { get; private set; }
    public bool RoundWasDraw { get; private set; }
    public bool RoundEndedOnTime { get; private set; }
    public Fighter? MatchWinner { get; private set; }

    public IReadOnlyList<MatchEvent> Events => _events;

    public Match(StageDefinition stage, Fighter p1, Fighter p2)
    {
        Stage = stage;
        P1 = p1;
        P2 = p2;
        StartRound();
    }

    public void Tick(FighterInput p1Input, FighterInput p2Input)
    {
        _events.Clear();
        PhaseTime++;

        bool control = Phase is MatchPhase.FightCall or MatchPhase.Fighting;
        P1.ControlEnabled = control && !P1.IsKnockedOut;
        P2.ControlEnabled = control && !P2.IsKnockedOut;

        Step(P1, p1Input, P2);
        Step(P2, p2Input, P1);

        if (Phase is MatchPhase.FightCall or MatchPhase.Fighting)
            ResolveHits();

        AutoTurn(P1, P2);
        AutoTurn(P2, P1);
        SeparateFighters();
        UpdateCamera();
        KeepOnScreen();

        UpdatePhase();
    }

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
            _events.Add(new MatchEvent(MatchEventKind.Swing, fighter.X, fighter.Y));
        if (fighter.Landed)
            _events.Add(new MatchEvent(MatchEventKind.FloorImpact, fighter.X, fighter.Y));
    }

    private void ResolveHits()
    {
        // collect first, then apply - so a trade (both hitting on the same tick) works both ways
        var contacts = new List<(Fighter Attacker, Fighter Defender, HitDefinition Hit, float X, float Y)>();
        FindContact(P1, P2, contacts);
        FindContact(P2, P1, contacts);

        foreach (var (attacker, defender, hit, x, y) in contacts)
        {
            var outcome = defender.ReceiveHit(attacker, hit);
            if (outcome == HitOutcome.Missed)
                continue;

            attacker.OnHitConnected(hit);

            var kind = outcome == HitOutcome.Guarded ? MatchEventKind.Guard
                : hit.Damage >= 50 || defender.State == FighterState.Fall ? MatchEventKind.HeavyHit
                : MatchEventKind.Hit;
            _events.Add(new MatchEvent(kind, x, y));
        }
    }

    private static void FindContact(Fighter attacker, Fighter defender,
        List<(Fighter, Fighter, HitDefinition, float, float)> contacts)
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
        float dx = opponent.X - fighter.X;
        if (Math.Abs(dx) > 1 && Math.Sign(dx) != fighter.Facing && fighter.CanTurn)
            fighter.TurnAround();
    }

    // fighters can't stand inside each other - push them apart by half the overlap each
    private void SeparateFighters()
    {
        float overlap = BodyOverlap();
        if (overlap <= 0)
            return;

        var (left, right) = LeftAndRight();
        left.Nudge(-overlap / 2);
        right.Nudge(overlap / 2);
    }

    private float BodyOverlap()
    {
        // lying down or flying through the air - let them pass
        if (P1.State is FighterState.Fall or FighterState.Down || P2.State is FighterState.Fall or FighterState.Down)
            return 0;

        // one is jumping over the other
        if (Math.Abs(P1.Y - P2.Y) >= Math.Min(P1.BodyHeight, P2.BodyHeight))
            return 0;

        var a = P1.BodySpan();
        var b = P2.BodySpan();
        return Math.Min(a.Right, b.Right) - Math.Max(a.Left, b.Left);
    }

    private (Fighter Left, Fighter Right) LeftAndRight()
    {
        if (P1.X != P2.X)
            return P1.X < P2.X ? (P1, P2) : (P2, P1);
        return P1.Facing > 0 ? (P1, P2) : (P2, P1);
    }

    private void UpdateCamera()
    {
        CameraX = Math.Clamp((P1.X + P2.X) / 2, Stage.CameraBoundLeft, Stage.CameraBoundRight);
        CameraY = Math.Clamp(Math.Min(P1.Y, P2.Y) * Stage.VerticalFollow, Math.Min(0, Stage.CameraBoundHigh), 0);
    }

    private void KeepOnScreen()
    {
        float halfWidth = Stage.LocalWidth / 2f;
        float min = Math.Max(Stage.LeftBound, CameraX - halfWidth + Stage.ScreenLeft);
        float max = Math.Min(Stage.RightBound, CameraX + halfWidth - Stage.ScreenRight);

        P1.ClampX(min, max);
        P2.ClampX(min, max);

        // if one of them is pinned against the edge, the other one takes the whole push
        float overlap = BodyOverlap();
        if (overlap > 0)
        {
            var (left, right) = LeftAndRight();
            if (left.X <= min + 0.01f)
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
        }
    }

    private void UpdateFighting()
    {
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
            float p1Share = (float)P1.Life / P1.MaxLife;
            float p2Share = (float)P2.Life / P2.MaxLife;
            RoundWinner = p1Share > p2Share ? P1 : p2Share > p1Share ? P2 : null;
        }
        else
        {
            RoundWinner = P1.IsKnockedOut && P2.IsKnockedOut ? null : P1.IsKnockedOut ? P2 : P1;

            // freeze for a moment on the KO hit
            P1.HitPause += 25;
            P2.HitPause += 25;
            var loser = RoundWinner == P1 ? P2 : P1;
            _events.Add(new MatchEvent(MatchEventKind.KnockOut, loser.X, loser.Y));
        }

        // a draw counts as a win for both, like MUGEN, so a match always ends
        RoundWasDraw = RoundWinner == null;
        if (RoundWinner != P2) P1Wins++;
        if (RoundWinner != P1) P2Wins++;

        _posesDone = false;
        SetPhase(MatchPhase.RoundOver);
    }

    private void UpdateRoundOver()
    {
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

        if (P1Wins >= RoundsToWin || P2Wins >= RoundsToWin)
        {
            MatchWinner = P1Wins > P2Wins ? P1 : P2Wins > P1Wins ? P2 : null;
            SetPhase(MatchPhase.MatchOver);
        }
        else
        {
            StartRound();
        }
    }

    private void StartRound()
    {
        RoundNumber++;
        TimeLeft = RoundSeconds;
        _timerTicks = 0;
        RoundWinner = null;
        RoundWasDraw = false;
        RoundEndedOnTime = false;
        CameraX = 0;
        CameraY = 0;

        // intros only play before the first round
        bool firstRound = RoundNumber == 1;
        P1.ResetForRound(Stage.P1StartX, 1, playIntro: firstRound);
        P2.ResetForRound(Stage.P2StartX, -1, playIntro: firstRound);
        SetPhase(firstRound ? MatchPhase.Intro : MatchPhase.RoundCall);
    }

    private void SetPhase(MatchPhase phase)
    {
        Phase = phase;
        PhaseTime = 0;

        if (phase == MatchPhase.RoundCall)
            _events.Add(new MatchEvent(MatchEventKind.RoundCall, 0, 0));
        else if (phase == MatchPhase.FightCall)
            _events.Add(new MatchEvent(MatchEventKind.Fight, 0, 0));
    }
}
