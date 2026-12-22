using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace CherryForge.Desktop.Graphics;

// Everything the fight throws on screen that isn't a fighter or a hit spark:
//   - the camera: it leans in when the fighters close up, punches in and tilts on big hits, kicks the way a
//     hit was going, rumbles while someone powers up, closes in on the loser at a KO and on whoever starts a
//     super, and goes all the way in for the cinematics
//   - ki: the power-up aura (flames, lightning, rocks lifting off the floor), blasts with trails, beams with
//     a rolling core and spiralling rings, the bursts when they hit or meet
//   - afterimages behind anyone moving fast
//   - the cinematics: black bars, the arena dropping into darkness, speed lines, flashes, inverted impact
//     frames, the red X-ray and its cracking bone, slams, comic shouts
//   - colour fringing on the hardest hits, and a red pulse round the screen when someone's nearly dead
// All of it is worked out from the Match each tick, for the screen only - it never touches the fight.
public sealed class FightFx
{
    private readonly Random _random = new(77);
    private readonly List<Mote> _motes = new();
    private readonly Dictionary<Character, Color> _kiColours = new();
    private readonly Dictionary<Projectile, Trail> _trails = new();
    private readonly List<Burst> _bursts = new();
    private readonly Dictionary<Fighter, Ghosts> _ghosts = new();
    private readonly List<Scorch> _scorches = new();

    // the floor cracking where someone's powering up: it spreads the longer they keep at it, and stays a while
    private sealed class Scorch
    {
        public Fighter Owner = null!;
        public float X, Strength;
        public int Seed, Idle;
    }

    // ---- the camera -----------------------------------------------------------------------------------

    public float Zoom { get; private set; } = 1f;
    public float Tilt { get; private set; }          // radians
    public Vector2 Focus { get; private set; }       // stage coordinates
    public Vector2 Kick { get; private set; }        // screen-space nudge, in world pixels
    public float Letterbox { get; private set; }
    public float Fringe { get; private set; }        // colour fringing, in world pixels

    private float _punch;        // a quick extra zoom that snaps back
    private float _tiltKick;     // a tilt that settles back to level
    private float _rumble;       // shaking from someone powering up
    private int _koFocus;        // ticks of closing in on whoever just got KO'd
    private Fighter? _koVictim;
    private float _danger;       // how near death the closest-to-dead fighter is, for the red pulse

    // ---- cinematics ---------------------------------------------------------------------------------

    private float _dark;
    private int _flash, _impact, _xray, _slam, _energy;
    private Color _flashColour = Color.White;
    private Vector2 _xrayAt, _energyAt, _slamAt;
    private Color _energyColour = ForgeColours.Ember;
    private Fighter? _beatAttacker;
    private int _beatIndex = -1;
    private bool _beatLanded;
    private bool _speedLines;
    private string _shout = "";
    private int _shoutTime;
    private readonly int[] _lastKiBars = new int[3];

    public bool InCinematic { get; private set; }

    private uint _ticks;   // counts ticks, so the shake's the same for every pass drawn in one frame

    // the two fighters, kept rather than made into a new array every frame
    private readonly Fighter[] _pair = new Fighter[2];

    private Fighter[] Pair(Match match)
    {
        _pair[0] = match.P1;
        _pair[1] = match.P2;
        return _pair;
    }

    private sealed class Mote
    {
        public Fighter Owner = null!;
        public float X, Y, VelX, VelY, Size;
        public int Age, Life;
        public MoteKind Kind;
        public Vector2[]? Bolt;
    }

    private enum MoteKind { Spark, Bolt, Rock, Dust }

    private sealed class Trail
    {
        public readonly Vector2[] Points = new Vector2[10];
        public int Count;
        public Color Colour;
        public float Size;
        public bool Beam;
        public int Seen;
    }

    private sealed class Burst
    {
        public Vector2 At;
        public Color Colour;
        public float Size;
        public int Age, Life;
    }

    private sealed class Ghosts
    {
        public readonly Vector2[] Positions = new Vector2[6];
        public int Count;
        public float Strength;
    }

    // a fighter's ki colour: the colour of their ki blast, or molten if they haven't got one
    public Color KiColour(Character character)
    {
        if (_kiColours.TryGetValue(character, out var colour))
            return colour;
        var energy = character.States.Values.Select(s => s.Projectile?.Energy).FirstOrDefault(e => e != null);
        colour = energy == null ? ForgeColours.Molten : new Color(energy.R, energy.G, energy.B);
        _kiColours[character] = colour;
        return colour;
    }

    public void Reset()
    {
        Zoom = 1f;
        Tilt = _tiltKick = _punch = _rumble = 0f;
        Kick = Vector2.Zero;
        Letterbox = Fringe = 0f;
        _dark = 0f;
        _flash = _impact = _xray = _slam = _energy = _shoutTime = _koFocus = 0;
        _koVictim = null;
        _beatIndex = -1;
        _beatAttacker = null;
        _motes.Clear();
        _trails.Clear();
        _bursts.Clear();
        _ghosts.Clear();
        _scorches.Clear();
    }

    // ---- things the fight screen tells it about -------------------------------------------------------

    // a hit landed: how hard, and which way it was going (1 = right, -1 = left)
    public void Hit(bool heavy, int direction)
    {
        _punch = Math.Max(_punch, heavy ? 0.06f : 0.025f);
        Kick += new Vector2(direction * (heavy ? 5f : 2.5f), heavy ? -1.5f : 0f);
        if (heavy)
        {
            _tiltKick += direction * 0.012f;
            Fringe = Math.Max(Fringe, 1.2f);
        }
    }

    public void KnockOut(Fighter victim)
    {
        _koVictim = victim;
        _koFocus = 110;
        _tiltKick += (_random.Next(2) == 0 ? -1 : 1) * 0.035f;
        Fringe = Math.Max(Fringe, 2.5f);
        _flash = Math.Max(_flash, 5);
        _flashColour = Color.White;
    }

    public void Clash(float x, float y)
    {
        _bursts.Add(new Burst { At = new Vector2(x, y), Colour = Color.White, Size = 40, Life = 26 });
        _punch = Math.Max(_punch, 0.05f);
        Fringe = Math.Max(Fringe, 1.5f);
    }

    // ---- once a tick, after the Match has stepped -------------------------------------------------------

    public void Update(Match match, HitSparks sparks, bool gore)
    {
        var cinematic = match.Cinematic;
        InCinematic = cinematic != null;
        _ticks++;

        UpdateCamera(match, cinematic);

        if (cinematic is { } c)
        {
            // a new beat winds up straight away, and goes off when its blow lands
            if (c.BeatIndex != _beatIndex || c.Attacker != _beatAttacker)
            {
                _beatIndex = c.BeatIndex;
                _beatAttacker = c.Attacker;
                _beatLanded = false;
                _speedLines = c.Beat.Has("speedlines") || c.Beat.Has("zoom");
            }
            if (!_beatLanded && c.BeatTick >= c.Strike)
            {
                _beatLanded = true;
                StartBeat(c, sparks, gore);
            }
        }
        else
        {
            _beatIndex = -1;
            _beatAttacker = null;
            _beatLanded = false;
            _speedLines = false;
        }

        Letterbox += ((cinematic != null ? 1f : 0f) - Letterbox) * 0.14f;
        bool blackout = cinematic is { } b && (b.Beat.Has("blackout") || b.IsMeltdown);
        float darkTarget = blackout ? 0.85f : cinematic != null ? 0.5f : 0f;
        _dark += (darkTarget - _dark) * 0.12f;

        if (_flash > 0) _flash--;
        if (_impact > 0) _impact--;
        if (_xray > 0) _xray--;
        if (_slam > 0) _slam--;
        if (_energy > 0) _energy--;
        if (_shoutTime > 0) _shoutTime--;
        if (_koFocus > 0) _koFocus--;

        UpdateKi(match);
        UpdateTrails(match);
        UpdateGhosts(match);
        UpdateMotes();

        foreach (var burst in _bursts)
            burst.Age++;
        _bursts.RemoveAll(bu => bu.Age > bu.Life);

        // the closest-to-dead fighter sets how hard the edges pulse red
        float lowest = Math.Min(match.P1.Life / (float)match.P1.MaxLife, match.P2.Life / (float)match.P2.MaxLife);
        _danger += ((match.Phase == MatchPhase.Fighting && lowest < 0.25f ? 1f - lowest / 0.25f : 0f) - _danger) * 0.05f;
    }

    private void UpdateCamera(Match match, CinematicState? cinematic)
    {
        var p1 = match.P1;
        var p2 = match.P2;
        var mid = new Vector2((p1.X.ToFloat() + p2.X.ToFloat()) / 2, Math.Min(p1.Y.ToFloat(), p2.Y.ToFloat()) - 50);
        float distance = MathF.Abs(p1.X.ToFloat() - p2.X.ToFloat());

        // where to look, and how close: close fighters get the camera leaning in, a super pause centres on
        // whoever started it, a KO closes in on the loser, and a cinematic goes right in
        // always a touch in, so a shake or a kick has room to move the picture
        float zoom = 1.04f + 0.1f * Math.Clamp(1f - (distance - 50f) / 130f, 0f, 1f);
        var focus = mid;
        if (cinematic is { } c)
        {
            // Directed: the wind-up framed on whoever's swinging, the blow on whoever it lands on, creeping in
            // through each beat and crashing in on the hit stop.
            var attacker = new Vector2(c.Attacker.X.ToFloat(), c.Attacker.Y.ToFloat() - 45);
            var victim = new Vector2(c.Victim.X.ToFloat(), c.Victim.Y.ToFloat() - 45);
            bool landed = c.BeatTick >= c.Strike;
            focus = Vector2.Lerp(attacker, victim, landed ? 0.62f : 0.38f);
            float progress = c.Beat.Ticks > 0 ? Math.Clamp(c.BeatTick / (float)c.Beat.Ticks, 0f, 1f) : 1f;
            zoom = c.Beat.Zoom * (0.96f + 0.07f * progress) + (c.Frozen ? 0.08f : 0f);
        }
        else if (match.SuperPauseOwner is { } owner)
        {
            focus = Vector2.Lerp(mid, new Vector2(owner.X.ToFloat(), owner.Y.ToFloat() - 50), 0.7f);
            zoom = Math.Max(zoom, 1.22f);
        }
        else if (_koFocus > 0 && _koVictim != null)
        {
            focus = Vector2.Lerp(mid, new Vector2(_koVictim.X.ToFloat(), _koVictim.Y.ToFloat() - 30), 0.6f);
            zoom = Math.Max(zoom, 1.3f);
        }

        // a cinematic whips from one framing to the next
        Focus = Vector2.Lerp(Focus == Vector2.Zero ? focus : Focus, focus, cinematic != null ? 0.24f : 0.16f);
        zoom += _punch;
        Zoom += (zoom - Zoom) * (zoom > Zoom ? 0.25f : 0.08f);

        // tilt: hits knock it off level, cinematic impacts more, and it always settles back
        // a cinematic goes off level one way then the other beat by beat, harder on the big blows and the hit stop
        float tiltTarget = 0f;
        if (cinematic is { } ci)
        {
            bool heavy = ci.Beat.Has("impact") || ci.Beat.Has("slam") || ci.Beat.Has("xray");
            tiltTarget = (ci.BeatIndex % 2 == 0 ? 1f : -1f) * (heavy ? 0.045f : 0.018f) * (ci.Frozen ? 1.4f : 1f);
        }
        _tiltKick *= 0.9f;
        Tilt += (tiltTarget + _tiltKick - Tilt) * 0.2f;

        // powering up shakes the ground
        bool charging = p1.IsCharging || p2.IsCharging;
        _rumble += ((charging ? 0.9f : 0f) - _rumble) * 0.1f;
        var rumble = _rumble > 0.05f ? new Vector2(_random.NextSingle() - 0.5f, _random.NextSingle() - 0.5f) * _rumble * 2f : Vector2.Zero;
        Kick = Kick * 0.8f + rumble * 0.2f;

        _punch *= 0.86f;
        Fringe *= 0.88f;
    }

    private void StartBeat(CinematicState c, HitSparks sparks, bool gore)
    {
        var beat = c.Beat;
        var chest = new Vector2(c.Victim.X.ToFloat(), c.Victim.Y.ToFloat() - 48);
        int away = c.Victim.X >= c.Attacker.X ? 1 : -1;
        _speedLines = beat.Has("speedlines") || beat.Has("zoom");

        if (beat.Damage > 0)
        {
            Kick += new Vector2(away * 6f, -2f);
            _punch = Math.Max(_punch, 0.05f);
        }
        if (beat.Has("flash"))
        {
            _flash = 7;
            _flashColour = Color.White;
        }
        if (beat.Has("impact"))
        {
            _impact = 4;
            Fringe = Math.Max(Fringe, 3f);
        }
        if (beat.Has("xray"))
        {
            _xray = 30;
            _xrayAt = chest;
            Fringe = Math.Max(Fringe, 2f);
            Shout(_random.Next(3) switch { 0 => "CRACK!", 1 => "SNAP!", _ => "BREAK!" });
        }
        if (beat.Has("slam"))
        {
            _slam = 26;
            _slamAt = new Vector2(c.Victim.X.ToFloat(), 0);
            sparks.Slam(c.Victim.X.ToFloat());
            Kick += new Vector2(0, 7f);
            Shout("SLAM!");
        }
        if (beat.Has("energy"))
        {
            _energy = 40;
            _energyAt = chest;
            _energyColour = KiColour(c.Attacker.Character);
            _flash = Math.Max(_flash, 10);
            _flashColour = Color.Lerp(Color.White, _energyColour, 0.4f);
            _bursts.Add(new Burst { At = chest, Colour = _energyColour, Size = 70, Life = 34 });
            sparks.KnockOutBurst(chest.X, chest.Y);
        }
        if (gore && (beat.Has("blood") || beat.Has("xray")) && (beat.Damage > 0 || c.IsMeltdown))
            sparks.Gush(chest.X, chest.Y, away, beat.Has("xray") ? 34 : 20);
    }

    private void Shout(string text)
    {
        _shout = text;
        _shoutTime = 34;
    }

    // ---- ki: powering up ------------------------------------------------------------------------------

    private void UpdateKi(Match match)
    {
        foreach (var fighter in Pair(match))
        {
            // a bar filling up: a ring of light bursts off them
            int bars = fighter.Ki / Fighter.KiPerBar;
            if (bars > _lastKiBars[fighter.PlayerNumber] && fighter.IsCharging)
            {
                var chest = new Vector2(fighter.X.ToFloat(), fighter.Y.ToFloat() - 45);
                _bursts.Add(new Burst { At = chest, Colour = KiColour(fighter.Character), Size = 46, Life = 22 });
                _punch = Math.Max(_punch, 0.03f);
            }
            _lastKiBars[fighter.PlayerNumber] = bars;

            var scorch = _scorches.LastOrDefault(sc => sc.Owner == fighter);
            if (fighter.IsCharging)
            {
                if (scorch == null || MathF.Abs(scorch.X - fighter.X.ToFloat()) > 8)
                    _scorches.Add(scorch = new Scorch { Owner = fighter, X = fighter.X.ToFloat(), Seed = _random.Next() });
                scorch.Strength = Math.Min(1f, scorch.Strength + 0.012f);
                scorch.Idle = 0;
            }

            if (!fighter.IsCharging)
                continue;

            float x = fighter.X.ToFloat(), y = fighter.Y.ToFloat();
            // sparks of ki streaming up through them
            for (int i = 0; i < 2; i++)
            {
                _motes.Add(new Mote
                {
                    Owner = fighter, Kind = MoteKind.Spark,
                    X = x + (_random.NextSingle() - 0.5f) * 30, Y = y - _random.NextSingle() * 70,
                    VelX = (_random.NextSingle() - 0.5f) * 0.3f, VelY = -1.5f - _random.NextSingle() * 2f,
                    Size = 0.8f + _random.NextSingle() * 1.2f, Life = 14 + _random.Next(12)
                });
            }
            // grit and stones lifting off the floor round their feet
            if (_random.Next(4) == 0)
            {
                _motes.Add(new Mote
                {
                    Owner = fighter, Kind = MoteKind.Rock,
                    X = x + (_random.NextSingle() - 0.5f) * 70, Y = y,
                    VelX = (_random.NextSingle() - 0.5f) * 0.2f, VelY = -0.3f - _random.NextSingle() * 0.6f,
                    Size = 0.6f + _random.NextSingle() * 1.4f, Life = 40 + _random.Next(40)
                });
            }
            // dust blown out along the floor
            if (_random.Next(3) == 0)
            {
                float side = _random.Next(2) == 0 ? -1 : 1;
                _motes.Add(new Mote
                {
                    Owner = fighter, Kind = MoteKind.Dust,
                    X = x + side * 10, Y = y - 2,
                    VelX = side * (1.2f + _random.NextSingle() * 1.4f), VelY = -0.1f,
                    Size = 6 + _random.NextSingle() * 6, Life = 24 + _random.Next(12)
                });
            }
            // a crack of lightning
            if (_random.Next(6) == 0)
            {
                var start = new Vector2(x + (_random.NextSingle() - 0.5f) * 40, y - 15 - _random.NextSingle() * 70);
                var points = new Vector2[6];
                points[0] = start;
                for (int i = 1; i < points.Length; i++)
                    points[i] = points[i - 1] + new Vector2((_random.NextSingle() - 0.5f) * 12, 4 + _random.NextSingle() * 6);
                _motes.Add(new Mote { Owner = fighter, Kind = MoteKind.Bolt, Bolt = points, Life = 4 });
            }
        }
    }

    private void UpdateMotes()
    {
        foreach (var scorch in _scorches)
            if (++scorch.Idle > 400)
                scorch.Strength -= 0.01f;
        _scorches.RemoveAll(sc => sc.Strength <= 0);
        if (_scorches.Count > 6)
            _scorches.RemoveAt(0);

        foreach (var mote in _motes)
        {
            mote.Age++;
            mote.X += mote.VelX;
            mote.Y += mote.VelY;
            if (mote.Kind == MoteKind.Dust)
            {
                mote.VelX *= 0.94f;
                mote.Size += 0.3f;
            }
        }
        _motes.RemoveAll(m => m.Age > m.Life);
    }

    // additive, over the fighters
    public void DrawAuras(SpriteBatch batch, Primitives primitives, Match match, StageDefinition stage,
        float cameraX, float cameraY, long tick)
    {
        foreach (var fighter in Pair(match))
            DrawGathering(batch, primitives, fighter, stage, cameraX, cameraY, tick);

        foreach (var fighter in Pair(match))
        {
            if (!fighter.IsCharging)
                continue;
            var colour = KiColour(fighter.Character);
            var feet = Screen(stage, cameraX, cameraY, fighter.X.ToFloat(), fighter.Y.ToFloat());
            float full = fighter.Ki / (float)Fighter.MaxKi;
            float size = 1f + full * 0.35f;

            // light pooling on the floor and round the body
            DrawEllipse(batch, primitives, feet, 52 * size, 9, colour * 0.45f);
            primitives.Dot(batch, feet + new Vector2(0, -38), 46 * size, colour * 0.18f, soft: true);

            // flames licking up all round them, the outer ones leaning out, flickering out of step
            for (int i = 0; i < 9; i++)
            {
                float across = (i - 4) / 4f;
                float flicker = 0.75f + 0.25f * MathF.Sin(tick * 0.7f + i * 1.9f);
                float height = (70 + 26 * MathF.Sin(tick * 0.45f + i * 2.3f)) * size * (1.15f - MathF.Abs(across) * 0.35f);
                var basePoint = feet + new Vector2(across * 20 * size, 2);
                primitives.FlameAt(batch, basePoint, 30 * size, height, across * 0.35f, colour * (0.32f * flicker));
            }
            // a hotter, whiter core of flame
            for (int i = 0; i < 4; i++)
            {
                float across = (i - 1.5f) / 1.5f;
                float height = (52 + 14 * MathF.Sin(tick * 0.8f + i * 1.3f)) * size;
                primitives.FlameAt(batch, feet + new Vector2(across * 9, 0), 18 * size, height, across * 0.15f,
                    Color.Lerp(colour, Color.White, 0.6f) * 0.28f);
            }
            // rings rising up through them
            float rise = (tick % 30) / 30f;
            DrawEllipse(batch, primitives, feet + new Vector2(0, -rise * 80), 28 * size * (1 - rise * 0.3f), 5,
                colour * (0.4f * (1 - rise)));
        }

        foreach (var mote in _motes)
        {
            var colour = KiColour(mote.Owner.Character);
            float fade = 1f - mote.Age / (float)mote.Life;
            switch (mote.Kind)
            {
                case MoteKind.Bolt when mote.Bolt is { } bolt:
                    for (int i = 1; i < bolt.Length; i++)
                    {
                        var a = Screen(stage, cameraX, cameraY, bolt[i - 1].X, bolt[i - 1].Y);
                        var b = Screen(stage, cameraX, cameraY, bolt[i].X, bolt[i].Y);
                        primitives.StreakLine(batch, a, b, colour * fade, 4f);
                        primitives.Line(batch, a, b, Color.White * fade, 1f);
                    }
                    break;
                case MoteKind.Spark:
                {
                    var at = Screen(stage, cameraX, cameraY, mote.X, mote.Y);
                    primitives.StreakLine(batch, at, at + new Vector2(0, 8 * mote.Size), colour * fade, mote.Size * 2.5f);
                    primitives.Dot(batch, at, mote.Size, Color.White * fade, soft: true);
                    break;
                }
                case MoteKind.Rock:
                {
                    var at = Screen(stage, cameraX, cameraY, mote.X, mote.Y);
                    primitives.Dot(batch, at, mote.Size * 2.5f, colour * (0.25f * fade), soft: true);
                    break;
                }
            }
        }
    }

    // the shot building up between the hands before it's thrown: a ball that swells and crackles, with
    // light being sucked into it from all round
    private void DrawGathering(SpriteBatch batch, Primitives primitives, Fighter fighter, StageDefinition stage,
        float cameraX, float cameraY, long tick)
    {
        if (fighter.State != FighterState.Attack || fighter.ActiveState?.Projectile is not { Energy: { Gather: { } gather } energy } shot)
            return;
        if (fighter.FrameIndex + 1 >= shot.Frame)
            return;

        float scale = fighter.Scale.ToFloat();
        var at = Screen(stage, cameraX, cameraY,
            fighter.X.ToFloat() + gather[0] * scale * fighter.Facing, fighter.Y.ToFloat() + gather[1] * scale);
        var colour = new Color(energy.R, energy.G, energy.B);
        float build = Math.Min(1f, fighter.StateTime / (energy.IsBeam ? 26f : 12f));
        float size = energy.Size * scale * (0.3f + 0.9f * build);
        float flicker = 0.85f + 0.15f * MathF.Sin(tick * 1.7f);

        primitives.Dot(batch, at, size * 3f, colour * (0.3f * build), soft: true);
        primitives.Dot(batch, at, size * 1.4f * flicker, colour * 0.9f, soft: true);
        primitives.Dot(batch, at, size * 0.6f, Color.White, soft: true);
        // streaks of light drawn in towards it
        uint seed = (uint)(tick / 3);
        for (int i = 0; i < 8; i++)
        {
            float angle = Hash(seed, i) * MathF.Tau;
            float phase = ((tick + i * 5) % 15) / 15f;
            var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
            float reach = size * (5f - phase * 4f);
            primitives.StreakLine(batch, at + dir * reach, at + dir * (reach - size * 1.5f), colour * (phase * build), 2f);
        }
        // and a crackle round its edge
        if (tick % 3 == 0)
        {
            float a = Hash(seed, 99) * MathF.Tau;
            var edge = at + new Vector2(MathF.Cos(a), MathF.Sin(a)) * size * 1.3f;
            primitives.Line(batch, at, edge, Color.White * build, 1f);
        }
    }

    // the light a ki shot throws back on whoever's firing it - the fight screen draws it as a glow over them
    public Color? FiringGlow(Fighter fighter, IReadOnlyList<Projectile> projectiles, long tick)
    {
        if (fighter.State != FighterState.Attack || fighter.ActiveState?.Projectile is not { Energy: { } energy })
            return null;
        bool beaming = projectiles.Any(p => p.Owner == fighter.PlayerNumber && p.Definition.Energy is { IsBeam: true });
        float amount = beaming ? 0.35f + 0.08f * MathF.Sin(tick * 0.9f) : 0.2f;
        return new Color(energy.R, energy.G, energy.B) * amount;
    }

    // normal blending, under the fighters: cracks in the floor, and the stones and dust (they're solid, not light)
    public void DrawGrit(SpriteBatch batch, Primitives primitives, StageDefinition stage, float cameraX, float cameraY)
    {
        foreach (var scorch in _scorches)
        {
            // a burnt patch, and cracks running out from it along the floor (flattened, it's lying down)
            var centre = Screen(stage, cameraX, cameraY, scorch.X, 1);
            DrawEllipse(batch, primitives, centre, 34 * scorch.Strength + 8, 5 * scorch.Strength + 1, new Color(8, 5, 5) * (0.6f * scorch.Strength));
            uint seed = (uint)scorch.Seed;
            for (int i = 0; i < 7; i++)
            {
                float side = Hash(seed, i) < 0.5f ? -1 : 1;
                var from = centre;
                float reach = (20 + Hash(seed, i + 20) * 40) * scorch.Strength;
                for (int s = 0; s < 4; s++)
                {
                    var to = from + new Vector2(side * reach / 4, (Hash(seed, i * 7 + s) - 0.5f) * 3);
                    primitives.Line(batch, from, to, new Color(4, 2, 2) * (0.9f * scorch.Strength), 1.2f - s * 0.2f);
                    from = to;
                }
            }
        }

        foreach (var mote in _motes)
        {
            float fade = 1f - mote.Age / (float)mote.Life;
            var at = Screen(stage, cameraX, cameraY, mote.X, mote.Y);
            if (mote.Kind == MoteKind.Rock)
                primitives.Dot(batch, at, mote.Size, new Color(26, 22, 22) * Math.Min(1f, fade * 2));
            else if (mote.Kind == MoteKind.Dust)
                primitives.Dot(batch, at, mote.Size, new Color(70, 62, 58) * (0.3f * fade), soft: true);
        }
    }

    // ---- ki: blasts and beams ---------------------------------------------------------------------------

    private void UpdateTrails(Match match)
    {
        foreach (var trail in _trails.Values)
            trail.Seen--;

        foreach (var projectile in match.Projectiles)
        {
            if (projectile.Definition.Energy is not { } energy)
                continue;

            // a beam low enough tears the floor up as it goes
            if (energy.IsBeam && projectile.Y.ToFloat() > -90 && _random.Next(2) == 0)
            {
                var owner = projectile.Owner == 1 ? match.P1 : match.P2;
                float along = projectile.StartX.ToFloat() + (projectile.X.ToFloat() - projectile.StartX.ToFloat()) * _random.NextSingle();
                _motes.Add(new Mote
                {
                    Owner = owner, Kind = MoteKind.Dust,
                    X = along, Y = -2,
                    VelX = projectile.Facing * (0.5f + _random.NextSingle()), VelY = -0.3f - _random.NextSingle() * 0.5f,
                    Size = 5 + _random.NextSingle() * 5, Life = 20 + _random.Next(14)
                });
            }
            if (!_trails.TryGetValue(projectile, out var trail))
            {
                _trails[projectile] = trail = new Trail
                {
                    Colour = new Color(energy.R, energy.G, energy.B),
                    Size = energy.Size * projectile.Scale.ToFloat(),
                    Beam = energy.IsBeam
                };
                // the shot leaving the hands
                _bursts.Add(new Burst
                {
                    At = new Vector2(projectile.StartX.ToFloat(), projectile.StartY.ToFloat()),
                    Colour = trail.Colour, Size = trail.Size * 2.2f, Life = 16
                });
                _punch = Math.Max(_punch, energy.IsBeam ? 0.05f : 0.02f);
                Kick -= new Vector2(projectile.Facing * (energy.IsBeam ? 4f : 1.5f), 0);
            }
            trail.Seen = 1;
            Array.Copy(trail.Points, 0, trail.Points, 1, trail.Points.Length - 1);
            trail.Points[0] = new Vector2(projectile.X.ToFloat(), projectile.Y.ToFloat());
            trail.Count = Math.Min(trail.Count + 1, trail.Points.Length);

            // a beam that's on someone shakes the camera
            if (energy.IsBeam && projectile.Cooldown == projectile.Definition.Every)
            {
                Kick += new Vector2(projectile.Facing * 2f, (_random.NextSingle() - 0.5f) * 2f);
                Fringe = Math.Max(Fringe, 1f);
                _bursts.Add(new Burst { At = trail.Points[0], Colour = trail.Colour, Size = trail.Size * 1.6f, Life = 10 });
            }
        }

        // gone this tick: it hit something, met something or fizzled - it goes out with a bang
        foreach (var (projectile, trail) in _trails.Where(t => t.Value.Seen <= 0).ToList())
        {
            if (trail.Count > 0)
                _bursts.Add(new Burst { At = trail.Points[0], Colour = trail.Colour, Size = trail.Size * (trail.Beam ? 3.5f : 2.6f), Life = 24 });
            _trails.Remove(projectile);
        }
    }

    public void DrawEnergy(SpriteBatch batch, Primitives primitives, Projectile projectile, StageDefinition stage,
        float cameraX, float cameraY, long tick, bool glow)
    {
        if (projectile.Definition.Energy is not { } energy)
            return;

        var colour = new Color(energy.R, energy.G, energy.B);
        var hot = Color.Lerp(colour, Color.White, 0.55f);
        float size = energy.Size * projectile.Scale.ToFloat();
        float wobble = 1f + 0.1f * MathF.Sin(tick * 1.3f + projectile.Age * 0.7f);
        var head = Screen(stage, cameraX, cameraY, projectile.X.ToFloat(), projectile.Y.ToFloat());
        float grow = Math.Min(1f, (projectile.Age + 1) / 5f);

        if (!glow)
        {
            // the solid part, so it reads against a bright background: a dark rim round the head
            primitives.Dot(batch, head, size * 1.05f * grow, Color.Black * 0.35f, soft: true);
            return;
        }

        // light on the floor under it
        var floor = Screen(stage, cameraX, cameraY, projectile.X.ToFloat(), 0);
        float height = MathF.Max(0, -projectile.Y.ToFloat());
        float near = Math.Clamp(1f - height / 140f, 0f, 1f);

        if (energy.IsBeam)
        {
            var start = Screen(stage, cameraX, cameraY, projectile.StartX.ToFloat(), projectile.StartY.ToFloat());
            float length = MathF.Abs(head.X - start.X);
            float thickness = size * 1.5f * wobble * grow;
            bool left = projectile.Facing < 0;
            var from = left ? head : start;
            int scroll = (int)(tick * 9) % primitives.Energy.Width;

            // the beam itself: a wide coloured glow, the streaky body rolling forward, and a white-hot core
            DrawBand(batch, primitives.SoftCircle, from, length, thickness * 2.6f, colour * 0.35f, null);
            DrawBand(batch, primitives.Energy, from, length, thickness * 1.25f, colour,
                new Rectangle(left ? scroll : -scroll, 0, Math.Max(1, (int)(length * 1.5f)), primitives.Energy.Height));
            DrawBand(batch, primitives.Energy, from, length, thickness * 0.75f, hot,
                new Rectangle(left ? -scroll * 2 : scroll * 2, 7, Math.Max(1, (int)(length * 0.9f)), primitives.Energy.Height - 14));
            DrawBand(batch, primitives.Streak, from, length, thickness * 0.3f, Color.White * 0.9f, null);

            // rings spiralling down it
            for (float along = (tick * 6) % 26; along < length; along += 26)
            {
                float x = left ? head.X + length - along : start.X + along;
                float squeeze = 0.5f + 0.5f * MathF.Sin(along * 0.2f + tick * 0.4f);
                batch.Draw(primitives.Ring, new Vector2(x, start.Y), null, hot * 0.5f, 0f,
                    new Vector2(primitives.Ring.Width / 2f), new Vector2(0.1f + 0.08f * squeeze, thickness * 1.3f / primitives.Ring.Height),
                    SpriteEffects.None, 0f);
            }

            // the hands it's pouring out of: a ball of it held there, flaring forward and back
            primitives.Dot(batch, start, size * 3.0f * wobble, colour * 0.45f, soft: true);
            primitives.Dot(batch, start, size * 1.6f * wobble, colour, soft: true);
            primitives.Dot(batch, start, size * 0.9f, Color.White, soft: true);
            float dirX = left ? -1 : 1;
            for (int i = 0; i < 5; i++)
            {
                float spread = (i - 2) * 0.22f + 0.05f * MathF.Sin(tick * 0.9f + i);
                var flare = new Vector2(MathF.Cos(spread) * dirX, MathF.Sin(spread));
                primitives.StreakLine(batch, start - flare * size * 1.2f, start + flare * size * (2.6f + (i % 2)), hot * 0.6f, size * 0.5f);
            }
            var floorStart = Screen(stage, cameraX, cameraY, projectile.StartX.ToFloat(), 0);
            DrawBand(batch, primitives.SoftCircle, new Vector2(Math.Min(floorStart.X, floor.X), floor.Y), MathF.Abs(floor.X - floorStart.X),
                size * 1.4f, colour * (0.35f * near), null);
        }
        else
        {
            // the trail it leaves, fading and narrowing behind it
            if (_trails.TryGetValue(projectile, out var trail))
            {
                for (int i = 1; i < trail.Count; i++)
                {
                    var a = Screen(stage, cameraX, cameraY, trail.Points[i - 1].X, trail.Points[i - 1].Y);
                    var b = Screen(stage, cameraX, cameraY, trail.Points[i].X, trail.Points[i].Y);
                    float t = 1f - i / (float)trail.Count;
                    primitives.StreakLine(batch, b, a + (a - b) * 0.5f, colour * (0.5f * t), size * 1.6f * t);
                }
            }
            DrawEllipse(batch, primitives, floor, size * 2.2f, size * 0.45f, colour * (0.5f * near));
        }

        // a beam's head pushes a cone of light in front of it
        if (energy.IsBeam)
        {
            float dirX = projectile.Facing;
            for (int i = 0; i < 6; i++)
            {
                float spread = (i - 2.5f) * 0.18f;
                var ray = new Vector2(MathF.Cos(spread) * dirX, MathF.Sin(spread));
                float reach = size * (2.4f + 0.8f * MathF.Sin(tick * 1.1f + i * 1.7f));
                primitives.StreakLine(batch, head, head + ray * reach, colour * 0.7f, size * 0.6f);
            }
            if (tick % 6 == 0)
                primitives.RingAt(batch, head, size * 2.2f, hot * 0.5f, 1.2f);
        }

        // the head: a big soft glow, a bright ball, wisps of energy whipping round it, a white core
        primitives.Dot(batch, head, size * 3.2f * wobble * grow, colour * 0.35f, soft: true);
        primitives.Dot(batch, head, size * 1.6f * wobble * grow, colour, soft: true);
        for (int i = 0; i < 3; i++)
        {
            float angle = tick * 0.35f + i * MathF.Tau / 3;
            var tip = head + new Vector2(MathF.Cos(angle), MathF.Sin(angle) * 0.7f) * size * 1.4f;
            primitives.StreakLine(batch, head, tip, hot * 0.7f, size * 0.5f);
        }
        primitives.Dot(batch, head, size * 0.8f * grow, Color.White, soft: true);
    }

    // a texture stretched along a horizontal band, centred on y
    private static void DrawBand(SpriteBatch batch, Texture2D texture, Vector2 from, float length, float thickness, Color colour, Rectangle? source)
    {
        if (length < 0.5f)
            return;
        var src = source ?? texture.Bounds;
        batch.Draw(texture, from, src, colour, 0f, new Vector2(0, src.Height / 2f),
            new Vector2(length / src.Width, thickness / src.Height), SpriteEffects.None, 0f);
    }

    // ---- afterimages ------------------------------------------------------------------------------------

    private void UpdateGhosts(Match match)
    {
        foreach (var fighter in Pair(match))
        {
            if (!_ghosts.TryGetValue(fighter, out var ghosts))
                _ghosts[fighter] = ghosts = new Ghosts();

            var now = new Vector2(fighter.X.ToFloat(), fighter.Y.ToFloat());
            float speed = ghosts.Count > 0 ? Vector2.Distance(now, ghosts.Positions[0]) : 0f;
            bool fast = speed > 2.6f || fighter.State is FighterState.Run || fighter.State == FighterState.Cinematic && speed > 1f;
            ghosts.Strength += ((fast ? 1f : 0f) - ghosts.Strength) * 0.25f;

            Array.Copy(ghosts.Positions, 0, ghosts.Positions, 1, ghosts.Positions.Length - 1);
            ghosts.Positions[0] = now;
            ghosts.Count = Math.Min(ghosts.Count + 1, ghosts.Positions.Length);
        }
    }

    // additive copies of the fighter where they just were, fading back along the way they came
    public void DrawAfterimages(SpriteBatch batch, FighterRenderer fighters, Fighter fighter, StageDefinition stage,
        float cameraX, float cameraY)
    {
        if (!_ghosts.TryGetValue(fighter, out var ghosts) || ghosts.Strength < 0.05f || ghosts.Count < 3)
            return;
        var colour = KiColour(fighter.Character);
        var now = ghosts.Positions[0];
        for (int i = 2; i < ghosts.Count; i += 2)
        {
            float fade = (1f - i / (float)ghosts.Positions.Length) * ghosts.Strength;
            var offset = ghosts.Positions[i] - now;
            fighters.DrawGlow(batch, fighter, stage, cameraX - offset.X, cameraY - offset.Y, colour * (0.35f * fade));
        }
    }

    // ---- cinematics and the big moments ----------------------------------------------------------------

    // over the arena, under the fighters: darkness and speed lines
    public void DrawBackdrop(SpriteBatch batch, Primitives primitives, StageDefinition stage, float cameraX, float cameraY, long tick)
    {
        if (_dark > 0.01f)
            primitives.Rect(batch, -20, -20, WorldView.Width + 40, WorldView.Height + 40, new Color(10, 2, 3) * _dark);

        if (_speedLines && InCinematic)
        {
            var centre = Screen(stage, cameraX, cameraY, Focus.X, Focus.Y);
            uint seed = (uint)(tick / 2) * 2654435761u;
            for (int i = 0; i < 44; i++)
            {
                float angle = Hash(seed, i * 3) * MathF.Tau;
                float inner = 70 + Hash(seed, i * 3 + 1) * 40;
                var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                primitives.StreakLine(batch, centre + dir * inner, centre + dir * 420, new Color(160, 20, 22) * 0.45f,
                    2 + Hash(seed, i * 3 + 2) * 3);
            }
        }
    }

    // additive, over everything in the world: bursts, the energy explosion, the slam's shockwave
    public void DrawWorldGlows(SpriteBatch batch, Primitives primitives, StageDefinition stage, float cameraX, float cameraY)
    {
        foreach (var burst in _bursts)
        {
            float t = burst.Age / (float)burst.Life;
            float fade = 1f - t;
            var at = Screen(stage, cameraX, cameraY, burst.At.X, burst.At.Y);
            primitives.Dot(batch, at, burst.Size * (0.6f + t * 0.8f), burst.Colour * (0.5f * fade), soft: true);
            primitives.Dot(batch, at, burst.Size * 0.4f * fade, Color.White * fade, soft: true);
            primitives.RingAt(batch, at, burst.Size * (0.3f + t * 1.4f), burst.Colour * fade);
            primitives.RingAt(batch, at, burst.Size * (0.2f + t * 2f), Color.White * (0.4f * fade), 0.3f);
            for (int i = 0; i < 8; i++)
            {
                float angle = i * MathF.Tau / 8 + burst.Size;
                var dir = new Vector2(MathF.Cos(angle), MathF.Sin(angle));
                primitives.StreakLine(batch, at + dir * burst.Size * t * 0.6f, at + dir * burst.Size * (0.4f + t * 1.2f),
                    burst.Colour * fade, 3f);
            }
        }
        if (_energy > 0)
        {
            float t = 1f - _energy / 40f;
            var at = Screen(stage, cameraX, cameraY, _energyAt.X, _energyAt.Y);
            primitives.Dot(batch, at, 30 + 140 * t, Color.White * (0.5f * (1 - t)), soft: true);
            primitives.Dot(batch, at, 20 + 80 * t, _energyColour * (0.8f * (1 - t)), soft: true);
            primitives.RingAt(batch, at, 20 + 160 * t, _energyColour * (1 - t));
        }
        if (_slam > 0)
        {
            float t = 1f - _slam / 26f;
            var floor = Screen(stage, cameraX, cameraY, _slamAt.X, 0);
            primitives.RingAt(batch, floor, 20 + 180 * t, ForgeColours.Ember * (1 - t), 0.18f);
            primitives.RingAt(batch, floor, 10 + 110 * t, Color.White * (0.6f * (1 - t)), 0.18f);
        }
    }

    // ---- getting the picture on screen -----------------------------------------------------------------

    // Draws the fight's world target onto the screen through the camera: zoomed in on Focus, tilted, kicked.
    // shake = the fight screen's own shake, in world pixels.
    public void Blit(SpriteBatch batch, Texture2D world, Rectangle area, Matrix transform, StageDefinition stage,
        float cameraX, float cameraY, float shake, Color colour)
    {
        var (source, centre, rotation) = Placement(world, transform, stage, cameraX, cameraY, shake);
        batch.Draw(world, area.Center.ToVector2(), source, colour, rotation, centre,
            new Vector2(area.Width / (float)source.Width, area.Height / (float)source.Height), SpriteEffects.None, 0f);
    }

    // the same, for a smaller copy of the fight (the bloom's glow) - so it sits exactly over it
    public void BlitCopy(SpriteBatch batch, Texture2D world, Texture2D copy, Rectangle area, Matrix transform, StageDefinition stage,
        float cameraX, float cameraY, float shake, Color colour)
    {
        var (source, _, rotation) = Placement(world, transform, stage, cameraX, cameraY, shake);
        float k = copy.Width / (float)world.Width;
        var scaled = new Rectangle((int)(source.X * k), (int)(source.Y * k),
            Math.Max(1, (int)MathF.Round(source.Width * k)), Math.Max(1, (int)MathF.Round(source.Height * k)));
        batch.Draw(copy, area.Center.ToVector2(), scaled, colour, rotation, new Vector2(scaled.Width / 2f, scaled.Height / 2f),
            new Vector2(area.Width / (float)scaled.Width, area.Height / (float)scaled.Height), SpriteEffects.None, 0f);
    }

    private (Rectangle Source, Vector2 Centre, float Rotation) Placement(Texture2D world, Matrix transform, StageDefinition stage,
        float cameraX, float cameraY, float shake)
    {
        // tilting needs a little extra zoom so the corners don't show
        float zoom = Math.Max(1f, Zoom) * (1f + MathF.Abs(Tilt) * 1.9f);
        float scale = transform.M11;
        var focus = Vector2.Transform(Screen(stage, cameraX, cameraY, Focus.X, Focus.Y), transform);
        var jitter = new Vector2(Hash(_ticks, 1) - 0.5f, Hash(_ticks, 2) - 0.5f) * shake;
        var kick = (Kick + jitter) * scale;

        int width = (int)(world.Width / zoom), height = (int)(world.Height / zoom);
        int x = Math.Clamp((int)(focus.X - width / 2f - kick.X), 0, world.Width - width);
        int y = Math.Clamp((int)(focus.Y - height * 0.55f - kick.Y), 0, world.Height - height);
        var source = new Rectangle(x, y, width, height);
        return (source, new Vector2(width / 2f, height / 2f), Tilt);
    }

    private static readonly BlendState RedOnly = new()
    {
        ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.Zero,
        AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.One,
        ColorWriteChannels = ColorWriteChannels.Red
    };

    private static readonly BlendState BlueOnly = new()
    {
        ColorSourceBlend = Blend.One, ColorDestinationBlend = Blend.Zero,
        AlphaSourceBlend = Blend.Zero, AlphaDestinationBlend = Blend.One,
        ColorWriteChannels = ColorWriteChannels.Blue
    };

    // colour fringing on the hardest hits: the red and blue of the picture slide apart for a moment
    public void DrawFringe(SpriteBatch batch, Texture2D world, Rectangle area, Matrix transform, StageDefinition stage,
        float cameraX, float cameraY, float shake, SamplerState sampler)
    {
        if (Fringe < 0.3f)
            return;
        float pixel = area.Width / (float)WorldView.Width * Fringe;
        var red = area;
        red.Offset((int)pixel, 0);
        var blue = area;
        blue.Offset(-(int)pixel, 0);
        batch.Begin(blendState: RedOnly, samplerState: sampler);
        Blit(batch, world, red, transform, stage, cameraX, cameraY, shake, Color.White);
        batch.End();
        batch.Begin(blendState: BlueOnly, samplerState: sampler);
        Blit(batch, world, blue, transform, stage, cameraX, cameraY, shake, Color.White);
        batch.End();
    }

    private static readonly BlendState Invert = new()
    {
        // white drawn over the screen like this flips every colour: an impact frame
        ColorSourceBlend = Blend.InverseDestinationColor,
        ColorDestinationBlend = Blend.Zero,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    private static readonly BlendState Multiply = new()
    {
        ColorSourceBlend = Blend.Zero,
        ColorDestinationBlend = Blend.SourceColor,
        AlphaSourceBlend = Blend.Zero,
        AlphaDestinationBlend = Blend.One
    };

    // over the whole picture, once it's on screen
    public void DrawScreen(SpriteBatch batch, Primitives primitives, Rectangle area, long tick)
    {
        if (_impact > 0)
        {
            batch.Begin(blendState: Invert);
            batch.Draw(primitives.Pixel, area, Color.White);
            batch.End();
        }
        if (_xray > 0)
        {
            // the picture goes blood red for a moment
            float t = _xray / 30f;
            batch.Begin(blendState: Multiply);
            batch.Draw(primitives.Pixel, area, Color.Lerp(Color.White, new Color(255, 40, 40), Math.Min(1f, t * 1.4f)));
            batch.End();
        }

        // red creeping in round the edges, pulsing like a heartbeat, when someone's nearly done
        if (_danger > 0.02f)
        {
            float beat = MathF.Pow(MathF.Max(0, MathF.Sin(tick * 0.11f)), 6);
            batch.Begin(blendState: BlendState.AlphaBlend);
            batch.Draw(primitives.Vignette, area, new Color(120, 0, 6) * (_danger * (0.35f + 0.4f * beat)));
            batch.End();
        }
        // the cinematics close in with a dark vignette too
        if (Letterbox > 0.02f)
        {
            batch.Begin(blendState: BlendState.AlphaBlend);
            batch.Draw(primitives.Vignette, area, Color.Black * (0.6f * Letterbox));
            batch.End();
        }

        if (_flash > 0)
        {
            batch.Begin(blendState: BlendState.Additive);
            batch.Draw(primitives.Pixel, area, _flashColour * (_flash / 8f));
            batch.End();
        }
    }

    // on the canvas, after the HUD: the black bars and the big comic shout
    public void DrawCanvas(SpriteBatch batch, ComicUi comic, BitmapFont big, Matrix canvas, long tick)
    {
        float w = CherryForgeGame.CanvasWidth, h = CherryForgeGame.CanvasHeight;
        if (Letterbox < 0.01f && _shoutTime == 0 && _xray == 0)
            return;

        batch.End();
        comic.Begin(canvas);
        float bar = 78 * Letterbox;
        if (bar > 0.5f)
        {
            comic.Quad(new(0, 0), new(w, 0), new(w, bar), new(0, bar), Color.Black);
            comic.Quad(new(0, h - bar), new(w, h - bar), new(w, h), new(0, h), Color.Black);
            comic.Quad(new(0, bar), new(w, bar), new(w, bar + 3), new(0, bar + 3), new Color(140, 10, 14));
            comic.Quad(new(0, h - bar - 3), new(w, h - bar - 3), new(w, h - bar), new(0, h - bar), new Color(140, 10, 14));
        }
        if (_shoutTime > 0)
        {
            float pop = 1f + Math.Max(0, _shoutTime - 28) * 0.08f;
            comic.Burst(new Vector2(w * 0.72f, h * 0.3f), 70 * pop, 110 * pop, 12, tick * 0.02f, new Color(150, 12, 16), border: 5);
        }
        if (_xray > 0)
            DrawCrack(comic, new Vector2(w * 0.5f, h * 0.42f), _xray / 30f);
        comic.Flush();
        batch.Begin(samplerState: SamplerState.LinearClamp, transformMatrix: canvas);

        if (_shoutTime > 0)
        {
            float pop = 1f + Math.Max(0, _shoutTime - 28) * 0.08f;
            ComicText.Extruded(batch, big, _shout, new Vector2(w * 0.72f, h * 0.3f), Color.White, new Color(60, 0, 4), 0.6f * pop, depth: 5, ink: 3);
        }
    }

    // the zig-zag of the crack through the bone, the same every time
    private static readonly Vector2[] CrackPath = MakeCrack();

    private static Vector2[] MakeCrack()
    {
        var rng = new Random(9);
        var points = new Vector2[7];
        points[0] = new Vector2(0, -28);
        for (int i = 1; i < points.Length; i++)
            points[i] = points[i - 1] + new Vector2((rng.NextSingle() - 0.5f) * 16, 10);
        return points;
    }

    // the X-ray: a bone, cracking apart
    private static void DrawCrack(ComicUi comic, Vector2 centre, float t)
    {
        var bone = new Color(235, 225, 205) * Math.Min(1f, t * 2);
        float len = 150;
        float apart = (1f - t) * 14;   // the two halves pull apart as it goes
        var a = centre - new Vector2(len + apart, 18);
        var b = centre + new Vector2(len + apart, 18);
        comic.Quad(a + new Vector2(0, -12), centre + new Vector2(-6 - apart, -14), centre + new Vector2(-6 - apart, 10), a + new Vector2(0, 12), bone);
        comic.Quad(centre + new Vector2(6 + apart, -10), b + new Vector2(0, -12), b + new Vector2(0, 12), centre + new Vector2(6 + apart, 14), bone);
        comic.Dot(a, 20, bone, 16);
        comic.Dot(b, 20, bone, 16);
        for (int i = 1; i < CrackPath.Length; i++)
        {
            var from = centre + CrackPath[i - 1];
            var to = centre + CrackPath[i];
            comic.Quad(from + new Vector2(-2, 0), from + new Vector2(2, 0), to + new Vector2(2, 0), to + new Vector2(-2, 0), ComicUi.Ink);
        }
    }

    // ---- helpers ------------------------------------------------------------------------------------

    private static Vector2 Screen(StageDefinition stage, float cameraX, float cameraY, float x, float y) =>
        new(stage.LocalWidth / 2f + x - cameraX, stage.ZOffset + y - cameraY);

    private static void DrawEllipse(SpriteBatch batch, Primitives primitives, Vector2 centre, float rx, float ry, Color colour)
    {
        var texture = primitives.SoftCircle;
        batch.Draw(texture, centre, null, colour, 0f, new Vector2(texture.Width / 2f, texture.Height / 2f),
            new Vector2(rx * 2 / texture.Width, ry * 2 / texture.Height), SpriteEffects.None, 0f);
    }

    // a cheap repeatable random number 0..1, so the speed lines don't allocate every frame
    private static float Hash(uint seed, int i)
    {
        uint h = seed ^ (uint)i * 0x9E3779B9u;
        h ^= h >> 15;
        h *= 0x2C1B3C6Du;
        h ^= h >> 12;
        return (h & 0xFFFFFF) / (float)0x1000000;
    }
}
