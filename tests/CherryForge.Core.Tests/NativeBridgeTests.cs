using System.Text;
using CherryForge.Core.Air;
using CherryForge.Core.Characters;
using CherryForge.Core.Fight;
using CherryForge.Core.Stages;
using CherryForge.Native;
using static CherryForge.Core.Tests.TestContent;

namespace CherryForge.Core.Tests;

// The fight as Unreal runs it (src/CherryForge.Native): the same fight frame for frame as the game itself,
// rollback through save and restore, the views Unreal draws from, and the C API on top.
public unsafe class NativeBridgeTests
{
    private static string ContentFolder => PathTo();

    private static InputButtons Press(int player, int frame)
    {
        var rng = new Random(player * 104729 + frame / 6);
        var directions = new[] { InputButtons.None, InputButtons.Left, InputButtons.Right, InputButtons.Down, InputButtons.Up };
        var buttons = new[] { InputButtons.None, InputButtons.X, InputButtons.Z, InputButtons.A, InputButtons.C, InputButtons.Forge };
        return directions[rng.Next(directions.Length)] | (frame % 6 < 2 ? buttons[rng.Next(buttons.Length)] : InputButtons.None);
    }

    private static FightSession NewSession(string p1 = "temper", string p2 = "kiln", string arena = "") =>
        new(new ContentRoot(ContentFolder), new FightOptions(p1, p2, arena));

    [Fact]
    public void It_runs_exactly_the_fight_the_game_runs()
    {
        var session = NewSession();
        var game = new Match(new StageDefinition(), new Fighter(Temper.Value, 1, 1), new Fighter(Kiln.Value, 2, 1));
        for (int frame = 0; frame < 1500; frame++)
        {
            var (p1, p2) = (Press(1, frame), Press(2, frame));
            session.Tick((ushort)p1, (ushort)p2);
            game.Tick(new FighterInput(p1), new FighterInput(p2));
            Assert.Equal(game.Checksum(), session.Checksum());
        }
        Assert.Equal(1500, session.Frame);
    }

    [Fact]
    public void Going_back_to_a_saved_frame_and_replaying_gives_the_same_fight()
    {
        var session = NewSession("arc", "grind");
        for (int f = 0; f < 300; f++)
            session.Tick((ushort)Press(1, f), (ushort)Press(2, f));
        int slot = session.Save();

        var first = new List<uint>();
        for (int f = 300; f < 420; f++)
        {
            session.Tick((ushort)Press(1, f), (ushort)Press(2, f));
            first.Add(session.Checksum());
        }

        Assert.True(session.Restore(slot, 300));
        Assert.Equal(300, session.Frame);
        for (int f = 300; f < 420; f++)
        {
            session.Tick((ushort)Press(1, f), (ushort)Press(2, f));
            Assert.Equal(first[f - 300], session.Checksum());
        }

        session.Forget(slot);
        Assert.False(session.Restore(slot, 300));
    }

    [Fact]
    public void The_views_say_where_everyone_is_and_what_theyre_doing()
    {
        var session = NewSession();
        for (int f = 0; f < 400; f++)
            session.Tick(0, 0);
        var match = session.MatchView();
        var p1 = session.FighterView(1);
        var p2 = session.FighterView(2);

        Assert.Equal(400, match.Frame);
        Assert.Equal((int)session.Match.Phase, match.Phase);
        Assert.Equal(session.Match.P1.X.ToFloat(), p1.X);
        Assert.Equal(session.Match.P2.X.ToFloat(), p2.X);
        Assert.True(p1.X < p2.X);
        Assert.Equal((1, -1), (p1.Facing, p2.Facing));
        Assert.Equal(p1.MaxLife, p1.Life);
        Assert.Equal(Fighter.MaxKi, p1.MaxKi);
        Assert.True(p1.Anim >= 0);
        Assert.InRange(p1.AnimTime, 0, p1.AnimLength < 0 ? int.MaxValue : p1.AnimLength);
    }

    [Fact]
    public void A_cpu_side_fights_by_itself()
    {
        var session = new FightSession(new ContentRoot(ContentFolder), new FightOptions("temper", "kiln", "", P2Cpu: 2, SkipIntros: true));
        bool moved = false;
        for (int f = 0; f < 900 && !moved; f++)
        {
            session.Tick(0, 0);
            moved = (session.FighterView(2).Flags & (int)CfFighterFlags.StartedMove) != 0;
        }
        Assert.True(moved);
    }

    [Fact]
    public void A_real_arena_gives_its_own_fight_space()
    {
        var session = NewSession(arena: "forge-floor");
        var arena = ArenaDefinition.Load(PathTo("arenas", "forge-floor")).Stage;
        Assert.Equal(arena.P1StartX, session.Match.Stage.P1StartX);
    }

    [Fact]
    public void Animation_time_counts_ticks_from_the_start_of_the_animation()
    {
        AirFrame Frame(int ticks) => new(0, 0, 0, 0, ticks, false, false, Array.Empty<ClsnBox>(), Array.Empty<ClsnBox>());
        var animation = new AirAction(0, new[] { Frame(3), Frame(4), Frame(5) }, 0);
        Assert.Equal((0, 12), FightSession.AnimationClock(animation, 0, 0f));
        Assert.Equal((5, 12), FightSession.AnimationClock(animation, 1, 0.5f));
        Assert.Equal((7, 12), FightSession.AnimationClock(animation, 2, 0f));

        var holds = new AirAction(0, new[] { Frame(3), Frame(-1) }, 0);
        Assert.Equal((3, -1), FightSession.AnimationClock(holds, 1, 0f));
        Assert.Equal((0, 0), FightSession.AnimationClock(null, 0, 0f));
    }

    [Fact]
    public void Animations_come_back_with_their_fighter_json_names()
    {
        var session = NewSession();
        Assert.Equal("stand", session.AnimationName(1, 0));
        Assert.Equal("hit-high-hard", session.AnimationName(2, 5002));

        // Temper's own animations are numbered as he loads, but they keep their names
        int jab = session.Match.P1.Character.Animations.Values.Single(a => a.Name == "jab").Number;
        Assert.True(jab >= StandardNames.FirstFreeAnimation);
        Assert.Equal("jab", session.AnimationName(1, jab));

        Assert.Equal("", session.AnimationName(1, 987654));
    }

    // ---- the C API itself, called through the same function pointers Unreal gets ---------------------

    private static byte[] Utf8(string text) => Encoding.UTF8.GetBytes(text + "\0");

    private static string LastError()
    {
        var buffer = new byte[256];
        fixed (byte* p = buffer)
        {
            delegate* unmanaged[Cdecl]<byte*, int, int> lastError = &Exports.LastError;
            int length = lastError(p, buffer.Length);
            return Encoding.UTF8.GetString(buffer, 0, length);
        }
    }

    private static int Create(string p1, string p2)
    {
        delegate* unmanaged[Cdecl]<byte*, int> open = &Exports.OpenContent;
        delegate* unmanaged[Cdecl]<Exports.CfOptions*, int> create = &Exports.Create;
        fixed (byte* root = Utf8(ContentFolder))
            Assert.Equal(1, open(root));
        fixed (byte* one = Utf8(p1))
        fixed (byte* two = Utf8(p2))
        fixed (byte* arena = Utf8(""))
        {
            var options = new Exports.CfOptions { P1 = one, P2 = two, Arena = arena, P1Cpu = -1, P2Cpu = -1, SkipIntros = 1 };
            return create(&options);
        }
    }

    [Fact]
    public void Through_the_C_api_a_fight_can_be_made_ticked_read_and_thrown_away()
    {
        int fight = Create("temper", "arc");
        Assert.True(fight > 0, LastError());

        delegate* unmanaged[Cdecl]<int, ushort, ushort, int> tick = &Exports.Tick;
        delegate* unmanaged[Cdecl]<int, int, CfFighterView*, int> fighter = &Exports.GetFighter;
        delegate* unmanaged[Cdecl]<int, CfMatchView*, int> match = &Exports.GetMatch;
        delegate* unmanaged[Cdecl]<int, CfEvent*, int, int> events = &Exports.Events;
        delegate* unmanaged[Cdecl]<int, void> destroy = &Exports.Destroy;

        for (int f = 0; f < 200; f++)
            Assert.Equal(1, tick(fight, (ushort)Press(1, f), 0));

        CfFighterView p1;
        CfMatchView state;
        Assert.Equal(1, fighter(fight, 1, &p1));
        Assert.Equal(1, match(fight, &state));
        Assert.Equal(200, state.Frame);
        Assert.Equal(0, fighter(fight, 3, &p1)); // there's no player 3

        CfEvent* happened = stackalloc CfEvent[32];
        Assert.InRange(events(fight, happened, 32), 0, 32);

        destroy(fight);
        Assert.Equal(0, tick(fight, 0, 0));
        Assert.Contains($"No fight {fight}", LastError());
    }

    [Fact]
    public void Through_the_C_api_an_animation_number_gives_its_name()
    {
        int fight = Create("temper", "kiln");
        Assert.True(fight > 0, LastError());

        delegate* unmanaged[Cdecl]<int, int, int, byte*, int, int> name = &Exports.AnimationName;
        delegate* unmanaged[Cdecl]<int, void> destroy = &Exports.Destroy;

        var buffer = new byte[64];
        fixed (byte* p = buffer)
        {
            int length = name(fight, 1, 0, p, buffer.Length);
            Assert.Equal("stand", Encoding.UTF8.GetString(buffer, 0, length));
            Assert.Equal(0, buffer[length]);

            // no buffer just gives the length; a small one gets as much as fits, still terminated
            Assert.Equal(5, name(fight, 1, 0, null, 0));
            Assert.Equal(2, name(fight, 1, 0, p, 3));
            Assert.Equal("st", Encoding.UTF8.GetString(buffer, 0, 2));
            Assert.Equal(0, buffer[2]);

            Assert.Equal(0, name(fight, 1, 987654, p, buffer.Length));
            Assert.Contains("987654", LastError());
            Assert.Equal(0, name(fight, 3, 0, p, buffer.Length));
            Assert.Contains("no player 3", LastError());
        }

        destroy(fight);
        Assert.Equal(0, name(fight, 1, 0, null, 0));
    }

    [Fact]
    public void A_fighter_that_doesnt_exist_fails_with_a_reason()
    {
        Assert.Equal(0, Create("temper", "nobody-at-all"));
        Assert.Contains("nobody-at-all", LastError());
    }

    [Fact]
    public void The_api_version_matches_the_header()
    {
        delegate* unmanaged[Cdecl]<int> version = &Exports.Version;
        Assert.Equal(Exports.ApiVersion, version());
        var header = File.ReadAllText(Path.Combine(FindRepo(), "src", "CherryForge.Native", "include", "cherryforge.h"));
        Assert.Contains($"#define CF_API_VERSION {Exports.ApiVersion}", header);
    }

    [Fact]
    public void The_headers_enums_line_up_with_the_game()
    {
        var header = File.ReadAllText(Path.Combine(FindRepo(), "src", "CherryForge.Native", "include", "cherryforge.h"));
        static string Constant(string prefix, string name) =>
            prefix + string.Concat(name.Select((c, i) => i > 0 && char.IsUpper(c) ? "_" + c : c.ToString())).ToUpperInvariant();

        static List<string> EnumIn(string header, string name)
        {
            int start = header.IndexOf($"enum {name} {{", StringComparison.Ordinal);
            int end = header.IndexOf("};", start, StringComparison.Ordinal);
            return header[(start + name.Length + 7)..end].Split(',').Select(s => s.Trim()).Where(s => s.Length > 0).ToList();
        }

        Assert.Equal(Enum.GetNames<FighterState>().Select(n => Constant("CF_STATE_", n)), EnumIn(header, "CfState"));
        Assert.Equal(Enum.GetNames<MatchPhase>().Select(n => Constant("CF_PHASE_", n)), EnumIn(header, "CfPhase"));
        Assert.Equal(Enum.GetNames<MatchEventKind>().Select(n => Constant("CF_EVENT_", n)), EnumIn(header, "CfEventKind"));
    }

    // the repo's root, from wherever the tests are running
    private static string FindRepo()
    {
        var folder = new DirectoryInfo(AppContext.BaseDirectory);
        while (folder != null && !File.Exists(Path.Combine(folder.FullName, "CherryForge.slnx")))
            folder = folder.Parent;
        return folder?.FullName ?? throw new DirectoryNotFoundException("Couldn't find the repo root");
    }
}
