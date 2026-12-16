using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;

namespace CherryForge.Native;

// One fight, as Unreal sees it: made from fighter and arena ids, ticked with both players' buttons, and
// read back as plain views. Everything the C API does goes through here, so it's tested like any other
// C# (Exports.cs is just the thin layer Unreal calls).
public sealed class FightSession
{
    private readonly Match _match;
    private readonly CpuController? _p1Cpu;
    private readonly CpuController? _p2Cpu;
    private readonly Dictionary<int, MatchSnapshot> _saved = new();
    private int _nextSlot = 1;

    public FightSession(ContentRoot content, FightOptions options)
    {
        var p1 = content.Fighter(options.P1);
        var p2 = content.Fighter(options.P2);
        var stage = content.Arena(options.Arena);
        var one = new Fighter(p1, 1, 1) { SimpleInputs = options.P1Simple };
        // the same fighter on both sides gets the other palette
        var two = new Fighter(p2, 2, p1.Id == p2.Id ? 2 : 1) { SimpleInputs = options.P2Simple };
        _match = new Match(stage, one, two, options.SkipIntros ? new MatchRules { PlayIntros = false } : null);
        if (options.P1Cpu >= 0)
            _p1Cpu = CpuController.For((CpuLevel)Math.Clamp(options.P1Cpu, 0, 2), seed: 11);
        if (options.P2Cpu >= 0)
            _p2Cpu = CpuController.For((CpuLevel)Math.Clamp(options.P2Cpu, 0, 2), seed: 22);
    }

    public Match Match => _match;
    public int Frame { get; private set; }

    // one tick of the fight. Buttons are CherryForge's InputButtons bits; a CPU side ignores its buttons.
    public void Tick(ushort p1Buttons, ushort p2Buttons)
    {
        var p1 = _p1Cpu?.NextInput(_match.P1, _match.P2) ?? new FighterInput((InputButtons)p1Buttons);
        var p2 = _p2Cpu?.NextInput(_match.P2, _match.P1) ?? new FighterInput((InputButtons)p2Buttons);
        _match.Tick(p1, p2);
        Frame++;
    }

    public uint Checksum() => _match.Checksum();

    // rollback: save the whole fight into a numbered slot, go back to it later, forget it when done
    public int Save()
    {
        int slot = _nextSlot++;
        _saved[slot] = _match.Save();
        return slot;
    }

    public bool Restore(int slot, int frame)
    {
        if (!_saved.TryGetValue(slot, out var snapshot))
            return false;
        _match.Restore(snapshot);
        Frame = frame;
        return true;
    }

    public void Forget(int slot) => _saved.Remove(slot);

    public CfMatchView MatchView()
    {
        var m = _match;
        return new CfMatchView
        {
            Frame = Frame,
            Phase = (int)m.Phase,
            PhaseTime = m.PhaseTime,
            Round = m.RoundNumber,
            P1Wins = m.P1Wins,
            P2Wins = m.P2Wins,
            TimeLeft = m.TimeLeft,
            CameraX = m.CameraX.ToFloat(),
            CameraY = m.CameraY.ToFloat(),
            SuperPauseTime = m.SuperPauseTime,
            SuperPauseOwner = m.SuperPauseOwner == null ? 0 : m.SuperPauseOwner == m.P1 ? 1 : 2,
            MatchWinner = m.MatchWinner == null ? 0 : m.MatchWinner == m.P1 ? 1 : 2,
            MeltdownTimeLeft = m.MeltdownTimeLeft,
            ProjectileCount = m.Projectiles.Count
        };
    }

    public CfFighterView FighterView(int player)
    {
        var f = player == 1 ? _match.P1 : _match.P2;
        var flags = (f.IsAirborne ? CfFighterFlags.Airborne : 0)
                    | (f.IsKnockedOut ? CfFighterFlags.KnockedOut : 0)
                    | (f.ControlEnabled ? CfFighterFlags.Control : 0)
                    | (f.SimpleInputs ? CfFighterFlags.SimpleInputs : 0)
                    | (f.IsCharging ? CfFighterFlags.Charging : 0)
                    | (f.StartedMoveThisTick ? CfFighterFlags.StartedMove : 0);
        var (time, length) = AnimationClock(f.Animation, f.FrameIndex, f.FrameProgress);
        return new CfFighterView
        {
            X = f.X.ToFloat(),
            Y = f.Y.ToFloat(),
            VelX = f.VelX.ToFloat(),
            VelY = f.VelY.ToFloat(),
            Facing = f.Facing,
            State = (int)f.State,
            StateTime = f.StateTime,
            Move = f.ActiveState?.Number ?? -1,
            Anim = f.AnimNumber,
            AnimFrame = f.FrameIndex,
            AnimTime = time,
            AnimLength = length,
            Life = f.Life,
            MaxLife = f.MaxLife,
            Ki = f.Ki,
            MaxKi = Fighter.MaxKi,
            Power = f.Power,
            MaxPower = f.MaxPower,
            HitPause = f.HitPause,
            Flags = (int)flags,
            Scale = f.Scale.ToFloat()
        };
    }

    public CfProjectileView ProjectileView(int index)
    {
        var p = _match.Projectiles[index];
        return new CfProjectileView
        {
            Owner = p.Owner,
            X = p.X.ToFloat(),
            Y = p.Y.ToFloat(),
            StartX = p.StartX.ToFloat(),
            StartY = p.StartY.ToFloat(),
            Facing = p.Facing,
            Beam = p.Definition.Energy is { IsBeam: true } ? 1 : 0,
            Anim = p.Animation?.Number ?? -1,
            AnimFrame = p.FrameIndex,
            Age = p.Age,
            TimeLeft = p.TimeLeft
        };
    }

    public IReadOnlyList<MatchEvent> Events => _match.Events;

    // the fighter.json name of one of a player's animations ("stand", "jab"), "" if they haven't got that number.
    // Custom animations are numbered in file order when a fighter loads, so Unreal goes by the name instead.
    public string AnimationName(int player, int number)
    {
        var fighter = player == 1 ? _match.P1 : _match.P2;
        return fighter.Character.FindAnimation(number)?.Name ?? "";
    }

    // Ticks since the animation began, and how long it is. Unreal plays its version of the same animation at
    // exactly this point, so what's drawn always matches the hitboxes.
    internal static (int Time, int Length) AnimationClock(Core.Air.AirAction? animation, int frameIndex, float progress)
    {
        if (animation == null || animation.Frames.Count == 0)
            return (0, 0);
        int time = 0, length = 0;
        bool forever = false;
        for (int i = 0; i < animation.Frames.Count; i++)
        {
            int ticks = animation.Frames[i].Time;
            if (ticks < 0)
            {
                forever = true;
                if (i < frameIndex)
                    continue;
            }
            if (i < frameIndex)
                time += Math.Max(ticks, 0);
            else if (i == frameIndex && ticks > 0)
                time += (int)MathF.Round(progress * ticks);
            length += Math.Max(ticks, 0);
        }
        return (time, forever ? -1 : length);
    }
}

// what a fight's made from. CPU levels: -1 = a person, 0 easy, 1 normal, 2 hard.
public sealed record FightOptions(string P1, string P2, string Arena, int P1Cpu = -1, int P2Cpu = -1,
    bool P1Simple = false, bool P2Simple = false, bool SkipIntros = false);

// The game's content folder: fighters and arenas, loaded once and shared by every fight
public sealed class ContentRoot
{
    private readonly string _root;
    private readonly Dictionary<string, Character> _fighters = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, StageDefinition> _arenas = new(StringComparer.OrdinalIgnoreCase);

    public ContentRoot(string root)
    {
        if (!Directory.Exists(Path.Combine(root, "fighters")))
            throw new DirectoryNotFoundException($"No fighters folder in {root}");
        _root = root;
    }

    public Character Fighter(string id)
    {
        if (_fighters.TryGetValue(id, out var known))
            return known;
        var path = Path.Combine(_root, "fighters", id, "fighter.json");
        if (!File.Exists(path))
            throw new FileNotFoundException($"No fighter called {id}", path);
        return _fighters[id] = Character.Load(path);
    }

    // an arena folder's fight space (bounds, start positions, floor). An empty id gets a plain one.
    public StageDefinition Arena(string id)
    {
        if (string.IsNullOrEmpty(id))
            return new StageDefinition();
        if (_arenas.TryGetValue(id, out var known))
            return known;
        var folder = Path.Combine(_root, "arenas", id);
        if (!Directory.Exists(folder))
            throw new DirectoryNotFoundException($"No arena called {id}");
        return _arenas[id] = ArenaDefinition.Load(folder).Stage;
    }
}
