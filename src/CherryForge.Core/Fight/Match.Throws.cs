using CherryForge.Core.Cns;
using CherryForge.Core.Numerics;

namespace CherryForge.Core.Fight;

// Throws: light punch + light kick close up. The thrower's move reaches its grab frame, and if the
// opponent is in reach and on the ground (not mid-hit or mid-block) they're caught. They then have
// EscapeWindow ticks to press light punch + light kick themselves and break free; otherwise they're
// thrown when the window closes. Command grabs (escape: false) can't be broken.
public sealed partial class Match
{
    public const int EscapeWindow = 12;

    // who's throwing (player number, 0 = nobody), how long they've been holding on, and the grab
    private int _throwOwner;
    private int _throwTicks;
    private GrabDefinition? _grab;

    public Fighter? Thrower => FighterFor(_throwOwner);

    // a throw move just reached its grab frame: catch the opponent if they're there to be caught
    private void CheckGrab(Fighter fighter)
    {
        if (fighter.PendingGrab is not { } grab)
            return;
        fighter.PendingGrab = null;

        var victim = Other(fighter);
        if (_throwOwner != 0 || Phase is not (MatchPhase.FightCall or MatchPhase.Fighting) || !victim.CanBeThrown)
            return;

        // range is in the thrower's own pixels, centre to centre
        if (Fix.Abs(victim.X - fighter.X) > (Fix)grab.Range * fighter.Scale)
            return; // whiffed - the move just plays out

        _throwOwner = PlayerNumberOf(fighter);
        _throwTicks = 0;
        _grab = grab;
        victim.Grabbed(facing: fighter.X >= victim.X ? 1 : -1);
        HoldVictim(fighter, victim);
        _events.Add(new MatchEvent(MatchEventKind.Grab, victim.X.ToFloat(), (victim.Y - 60).ToFloat()));
    }

    // every tick of a throw: keep the victim in the thrower's hands, watch for an escape, then throw
    private void UpdateThrow()
    {
        if (Thrower is not { } thrower || _grab is not { } grab)
            return;

        var victim = Other(thrower);
        _throwTicks++;

        if (_throwTicks <= EscapeWindow && grab.Escapable && victim.Commands.PressedTogether(InputButtons.X, InputButtons.A))
        {
            thrower.Stagger();
            victim.Stagger();
            EndThrow();
            _events.Add(new MatchEvent(MatchEventKind.ThrowEscape, (thrower.X + victim.X).ToFloat() / 2, (victim.Y - 60).ToFloat()));
            return;
        }

        if (_throwTicks <= EscapeWindow)
        {
            HoldVictim(thrower, victim);
            return;
        }

        // over the shoulder: they land on the other side
        if (grab.Behind)
            victim.PlaceAt(thrower.X - (thrower.BodyFront + victim.BodyBack) * thrower.Facing);

        victim.TakeThrow(thrower, grab);
        EndThrow();
        _events.Add(new MatchEvent(MatchEventKind.HeavyHit, victim.X.ToFloat(), (victim.Y - 60).ToFloat()));

        // a Heartfire that's a grab (Anvil's Final Weld) turns into its sequence once the throw lands
        if (thrower.ActiveState is { Cinematic: not null } move && Phase is MatchPhase.FightCall or MatchPhase.Fighting)
            StartCinematic(thrower, move);
    }

    // right in front of the thrower, touching
    private static void HoldVictim(Fighter thrower, Fighter victim) =>
        victim.PlaceAt(thrower.X + (thrower.BodyFront + victim.BodyBack) * thrower.Facing);

    private void EndThrow()
    {
        _throwOwner = 0;
        _throwTicks = 0;
        _grab = null;
    }
}
