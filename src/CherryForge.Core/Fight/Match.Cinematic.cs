using CherryForge.Core.Cns;
using CherryForge.Core.Numerics;

namespace CherryForge.Core.Fight;

// Cinematics: a Heartfire that lands, or a Meltdown that starts, plays out as a scripted sequence.
// The fight stops (no clock, no hits, no inputs) and the Match walks both fighters through the move's
// beats - who plays what, where they stand, how much damage each beat does. The game reads Cinematic to
// close the camera in and throw the flashes, shakes and impact frames on screen.
//
// It's all plain state (owner, beat, tick, targets), so it rolls back like everything else.
public sealed partial class Match
{
    private int _cinematicOwner;   // player number, 0 = none running
    private int _cinematicMove;    // the move it came from (its state number)
    private int _cinematicBeat;
    private int _cinematicTick;
    private Fix _attackerTargetX, _victimTargetX;

    // how close to the walls the pair can be pushed
    private static readonly Fix WallRoom = 24;

    public CinematicState? Cinematic
    {
        get
        {
            if (_cinematicOwner == 0 || CinematicFor(FighterFor(_cinematicOwner)!) is not { } definition)
                return null;
            var attacker = FighterFor(_cinematicOwner)!;
            return new CinematicState(attacker, Other(attacker), definition.Beats[_cinematicBeat], _cinematicBeat,
                _cinematicTick, definition.Beats.Count, Phase == MatchPhase.Meltdown, _cinematicMove);
        }
    }

    public bool InCinematic => _cinematicOwner != 0;

    private CinematicDefinition? CinematicFor(Fighter attacker) =>
        attacker.Character.States.TryGetValue(_cinematicMove, out var state) ? state.Cinematic : null;

    // a Heartfire's hit just landed, or a Meltdown just started
    private void StartCinematic(Fighter attacker, StateDefinition move)
    {
        if (_cinematicOwner != 0 || move.Cinematic == null)
            return;

        var victim = Other(attacker);
        _cinematicOwner = PlayerNumberOf(attacker);
        _cinematicMove = move.Number;
        _cinematicBeat = 0;
        _cinematicTick = 0;

        // any projectiles in the air just fizzle - nothing gets in the way of this
        foreach (var projectile in _projectiles)
            projectile.Spend();
        _projectiles.RemoveAll(p => p.Spent);

        attacker.EnterCinematic();
        victim.EnterCinematic();
        victim.FaceTowards(attacker.X);
        attacker.FaceTowards(victim.X);
        _events.Add(new MatchEvent(MatchEventKind.CinematicStart, victim.X.ToFloat(), victim.Y.ToFloat()));
    }

    private void UpdateCinematic()
    {
        var attacker = FighterFor(_cinematicOwner)!;
        var victim = Other(attacker);
        var definition = CinematicFor(attacker);
        if (definition == null)
        {
            _cinematicOwner = 0;
            return;
        }

        var beat = definition.Beats[_cinematicBeat];
        bool last = _cinematicBeat == definition.Beats.Count - 1;
        if (_cinematicTick == 0)
            BeginBeat(attacker, victim, beat, last);

        // glide into place over the first few ticks of the beat
        int remaining = beat.Glide - _cinematicTick;
        if (remaining > 0)
        {
            var attackerY = -Fix.FromFloat(beat.AttackerLift) * attacker.Scale;
            var victimY = -Fix.FromFloat(beat.Lift) * attacker.Scale;
            attacker.MoveTo(attacker.X + (_attackerTargetX - attacker.X) / remaining, attacker.Y + (attackerY - attacker.Y) / remaining);
            victim.MoveTo(victim.X + (_victimTargetX - victim.X) / remaining, victim.Y + (victimY - victim.Y) / remaining);
        }

        attacker.CinematicStep();
        victim.CinematicStep();

        // the Combat Lab's full meters stay full through it
        if (Rules.Training && FullMeters)
            foreach (var fighter in new[] { P1, P2 })
            {
                fighter.SetPower(fighter.MaxPower);
                fighter.SetKi(Fighter.MaxKi);
            }

        if (++_cinematicTick >= beat.Ticks)
        {
            _cinematicTick = 0;
            if (++_cinematicBeat >= definition.Beats.Count)
                EndCinematic(attacker, victim, definition);
        }

        UpdateCamera();
    }

    private void BeginBeat(Fighter attacker, Fighter victim, CinematicBeat beat, bool last)
    {
        attacker.Act(beat.Attacker);
        victim.Act(beat.Victim);

        // where they're heading: the gap is measured from the attacker, and if that would put the victim
        // through a wall the attacker gives ground instead
        _attackerTargetX = attacker.X;
        _victimTargetX = victim.X;
        if (beat.Gap > 0)
        {
            var gap = Fix.FromFloat(beat.Gap) * attacker.Scale * attacker.Facing;
            var victimX = Fix.Clamp(attacker.X + gap, _bounds.Left + WallRoom, _bounds.Right - WallRoom);
            _victimTargetX = victimX;
            _attackerTargetX = Fix.Clamp(victimX - gap, _bounds.Left + WallRoom, _bounds.Right - WallRoom);
        }

        if (beat.Damage > 0)
        {
            victim.TakeCinematicDamage(beat.Damage, attacker, canKill: last);
            var kind = beat.Has("impact") || beat.Has("slam") || beat.Has("xray")
                ? MatchEventKind.CinematicImpact
                : MatchEventKind.HeavyHit;
            _events.Add(new MatchEvent(kind, ((attacker.X + victim.X) * Fix.Half).ToFloat(), (victim.Y - 50).ToFloat()));
        }
        if (beat.Has("energy"))
            _events.Add(new MatchEvent(MatchEventKind.ProjectileFired, victim.X.ToFloat(), (victim.Y - 50).ToFloat()));
    }

    private void EndCinematic(Fighter attacker, Fighter victim, CinematicDefinition definition)
    {
        _cinematicOwner = 0;
        _cinematicBeat = 0;
        _cinematicTick = 0;
        attacker.LeaveCinematic();

        // a Meltdown ends with the finish: the effect plays on whatever's left of them
        if (Phase == MatchPhase.Meltdown)
        {
            victim.HoldForFinish();
            var effect = attacker.Character.States.TryGetValue(_cinematicMove, out var move) ? move.Finish?.Effect : null;
            _finishEffect = effect ?? "";
            _finishTime = PhaseTime;
            _events.Add(new MatchEvent(MatchEventKind.MeltdownFinish, victim.X.ToFloat(), victim.Y.ToFloat()));
            return;
        }

        victim.FaceTowards(attacker.X);
        victim.LaunchFromCinematic(Fix.FromFloat(definition.LaunchX) * attacker.Scale, Fix.FromFloat(definition.LaunchY) * attacker.Scale);
        if (victim.IsKnockedOut)
            _events.Add(new MatchEvent(MatchEventKind.KnockOut, victim.X.ToFloat(), victim.Y.ToFloat()));
    }
}

// What the game needs to draw a cinematic: who's in it, and the beat that's playing.
public readonly record struct CinematicState(Fighter Attacker, Fighter Victim, CinematicBeat Beat, int BeatIndex,
    int BeatTick, int BeatCount, bool IsMeltdown, int Move);
