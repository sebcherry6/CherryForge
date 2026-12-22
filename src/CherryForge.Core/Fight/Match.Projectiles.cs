using CherryForge.Core.Numerics;

namespace CherryForge.Core.Fight;

// Projectiles: a move with a "projectile" fires one on its firing frame. It flies on its own, and
// hits (or gets blocked) like a normal attack, then it's gone. Two that meet cancel each other out.
// Each fighter can only have one on screen at a time.
public sealed partial class Match
{
    // how close an opponent's projectile has to be before holding back raises the guard
    private static readonly Fix IncomingRange = 120;

    // projectiles further than this from the middle of the screen have flown off it
    private static readonly Fix OffScreen = 260;

    private readonly List<Projectile> _projectiles = new();

    public IReadOnlyList<Projectile> Projectiles => _projectiles;

    // start of each tick: who has one out, and who has one coming at them
    private void UpdateProjectileFlags()
    {
        foreach (var fighter in _both)
        {
            int number = PlayerNumberOf(fighter);
            bool mine = false, incoming = false;
            foreach (var p in _projectiles)
            {
                if (p.Spent)
                    continue;
                if (p.Owner == number)
                    mine = true;
                else if (IsComingAt(p, fighter))
                    incoming = true;
            }
            fighter.ProjectileOut = mine;
            fighter.ProjectileIncoming = incoming;
        }
    }

    private static bool IsComingAt(Projectile projectile, Fighter fighter)
    {
        // one that sits still (Solder's mine) is a threat from either side
        if (projectile.VelX == Fix.Zero)
            return Fix.Abs(fighter.X - projectile.X) < IncomingRange;

        var ahead = (fighter.X - projectile.X) * (projectile.VelX >= Fix.Zero ? 1 : -1);
        return ahead > -(Fix)20 && ahead < IncomingRange;
    }

    // a move just reached its firing frame
    private void FireProjectile(Fighter fighter)
    {
        if (fighter.PendingProjectile is not { } shot)
            return;
        fighter.PendingProjectile = null;

        int owner = PlayerNumberOf(fighter);
        if (_projectiles.Any(p => p.Owner == owner && !p.Spent))
            return;

        var projectile = Projectile.Fire(owner, fighter, shot);
        _projectiles.Add(projectile);
        _events.Add(new MatchEvent(MatchEventKind.ProjectileFired, projectile.X.ToFloat(), projectile.Y.ToFloat()));
    }

    private void UpdateProjectiles()
    {
        if (_projectiles.Count == 0)
            return;

        foreach (var projectile in _projectiles)
        {
            projectile.Update();

            // a beam is only there while it's being poured out: it follows the hands, and the moment its owner
            // is hit, or lets go, it's gone. It can run off the screen - it's still joined to them.
            if (projectile.Definition.Energy is { IsBeam: true })
            {
                var owner = FighterFor(projectile.Owner)!;
                if (owner.State != FighterState.Attack || owner.ActiveState?.Number != projectile.FiredFrom)
                    projectile.Spend();
                else
                    projectile.HoldAt(owner);
                continue;
            }
            if (Fix.Abs(projectile.X - CameraX) > OffScreen)
                projectile.Spend();
        }

        // two meeting in the middle cancel each other out
        foreach (var mine in _projectiles.Where(p => p.Owner == 1 && !p.Spent))
        {
            foreach (var theirs in _projectiles.Where(p => p.Owner == 2 && !p.Spent))
            {
                if (!mine.CanHitNow || !theirs.CanHitNow || !mine.AttackBoxes().Any(a => theirs.AttackBoxes().Any(a.Intersects)))
                    continue;

                // each loses a hit: a blast against a blast cancels out, a beam pushes through a blast
                mine.UseHit();
                theirs.UseHit();
                _events.Add(new MatchEvent(MatchEventKind.ProjectileClash,
                    ((mine.X + theirs.X) * Fix.Half).ToFloat(), ((mine.Y + theirs.Y) * Fix.Half).ToFloat()));
                break;
            }
        }

        if (Phase is MatchPhase.FightCall or MatchPhase.Fighting)
        {
            foreach (var projectile in _projectiles.Where(p => p.CanHitNow))
                HitWith(projectile);
        }

        _projectiles.RemoveAll(p => p.Spent);
    }

    private void HitWith(Projectile projectile)
    {
        var owner = FighterFor(projectile.Owner)!;
        var defender = Other(owner);

        foreach (var attackBox in projectile.AttackBoxes())
        {
            foreach (var hurtBox in defender.HurtBoxes())
            {
                if (!attackBox.Intersects(hurtBox))
                    continue;

                // a beam's hits push them back; its last one knocks them down
                var hit = projectile.Definition.Hit;
                if (projectile.Definition.Hits > 1 && !projectile.IsLastHit)
                    hit = hit with { Fall = false, GroundHitTime = Math.Max(hit.GroundHitTime, projectile.Definition.Every + 8) };
                var outcome = defender.ReceiveHit(owner, hit, hitFrom: projectile.X, firedFrom: projectile.FiredFrom);
                if (outcome == HitOutcome.Missed)
                    return; // e.g. they're on the floor - it flies on over them

                projectile.UseHit();
                var (x, y) = attackBox.OverlapCentre(hurtBox);
                if (outcome == HitOutcome.Countered)
                {
                    _events.Add(new MatchEvent(MatchEventKind.Counter, x.ToFloat(), y.ToFloat()));
                    StartSuperPause(defender);
                    return;
                }

                var kind = outcome == HitOutcome.Armoured ? MatchEventKind.Armour
                    : outcome == HitOutcome.Guarded ? MatchEventKind.Guard
                    : hit.Damage >= 50 || defender.State == FighterState.Fall ? MatchEventKind.HeavyHit
                    : MatchEventKind.Hit;
                _events.Add(new MatchEvent(kind, x.ToFloat(), y.ToFloat()));
                return;
            }
        }
    }
}
