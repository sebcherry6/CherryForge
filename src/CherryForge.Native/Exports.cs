using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using System.Text;

namespace CherryForge.Native;

// The C API Unreal calls (include/cherryforge.h). Every function is a thin wrapper round FightSession:
// fights are numbered handles, nothing throws across the boundary (a failure returns 0 or -1 and
// cf_last_error says why), and strings come in as UTF-8.
public static unsafe class Exports
{
    // goes up whenever a struct or a function in the header changes
    public const int ApiVersion = 2;

    [StructLayout(LayoutKind.Sequential)]
    public struct CfOptions
    {
        public byte* P1;                  // fighter ids, UTF-8
        public byte* P2;
        public byte* Arena;               // arena id ("" for a plain one)
        public int P1Cpu, P2Cpu;          // -1 = a person, 0-2 = CPU easy/normal/hard
        public int P1Simple, P2Simple;    // 1 = simple inputs
        public int SkipIntros;            // 1 = straight to "round 1"
    }

    private static readonly object Gate = new();
    private static readonly Dictionary<int, FightSession> Fights = new();
    private static ContentRoot? _content;
    private static int _nextFight = 1;
    private static string _lastError = "";

    private static int Fail(Exception e, int result = 0)
    {
        _lastError = e.Message;
        return result;
    }

    private static FightSession? Find(int fight)
    {
        lock (Gate)
        {
            if (Fights.TryGetValue(fight, out var session))
                return session;
        }
        _lastError = $"No fight {fight}";
        return null;
    }

    private static string Text(byte* utf8) => utf8 == null ? "" : Marshal.PtrToStringUTF8((nint)utf8) ?? "";

    [UnmanagedCallersOnly(EntryPoint = "cf_api_version", CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int Version() => ApiVersion;

    // where the game's content folder is (fighters/, arenas/). Once, before any fight. 1 = fine.
    [UnmanagedCallersOnly(EntryPoint = "cf_open_content", CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int OpenContent(byte* root)
    {
        try
        {
            _content = new ContentRoot(Text(root));
            return 1;
        }
        catch (Exception e)
        {
            return Fail(e);
        }
    }

    // a new fight: its handle, or 0 if it couldn't be made
    [UnmanagedCallersOnly(EntryPoint = "cf_create", CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int Create(CfOptions* options)
    {
        try
        {
            if (_content == null)
                throw new InvalidOperationException("Call cf_open_content first");
            var o = *options;
            var session = new FightSession(_content, new FightOptions(Text(o.P1), Text(o.P2), Text(o.Arena),
                o.P1Cpu, o.P2Cpu, o.P1Simple != 0, o.P2Simple != 0, o.SkipIntros != 0));
            lock (Gate)
            {
                int handle = _nextFight++;
                Fights[handle] = session;
                return handle;
            }
        }
        catch (Exception e)
        {
            return Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "cf_destroy", CallConvs = new[] { typeof(CallConvCdecl) })]
    public static void Destroy(int fight)
    {
        lock (Gate)
            Fights.Remove(fight);
    }

    // one tick, 1/60th of a second, with both players' buttons (CF_BUTTON_* bits). 1 = fine.
    [UnmanagedCallersOnly(EntryPoint = "cf_tick", CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int Tick(int fight, ushort p1, ushort p2)
    {
        try
        {
            var session = Find(fight);
            if (session == null)
                return 0;
            session.Tick(p1, p2);
            return 1;
        }
        catch (Exception e)
        {
            return Fail(e);
        }
    }

    [UnmanagedCallersOnly(EntryPoint = "cf_match", CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int GetMatch(int fight, CfMatchView* view)
    {
        var session = Find(fight);
        if (session == null || view == null)
            return 0;
        *view = session.MatchView();
        return 1;
    }

    // player 1 or 2
    [UnmanagedCallersOnly(EntryPoint = "cf_fighter", CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int GetFighter(int fight, int player, CfFighterView* view)
    {
        var session = Find(fight);
        if (session == null || view == null || player is not (1 or 2))
            return 0;
        *view = session.FighterView(player);
        return 1;
    }

    // fills up to `most` projectiles, returns how many it wrote
    [UnmanagedCallersOnly(EntryPoint = "cf_projectiles", CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int Projectiles(int fight, CfProjectileView* views, int most)
    {
        var session = Find(fight);
        if (session == null || views == null)
            return 0;
        int count = Math.Min(most, session.Match.Projectiles.Count);
        for (int i = 0; i < count; i++)
            views[i] = session.ProjectileView(i);
        return count;
    }

    // what happened on the last tick (hits, swings, KOs...) for sounds and effects. Returns how many.
    [UnmanagedCallersOnly(EntryPoint = "cf_events", CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int Events(int fight, CfEvent* events, int most)
    {
        var session = Find(fight);
        if (session == null || events == null)
            return 0;
        var happened = session.Events;
        int count = Math.Min(most, happened.Count);
        for (int i = 0; i < count; i++)
            events[i] = new CfEvent { Kind = (int)happened[i].Kind, X = happened[i].X, Y = happened[i].Y };
        return count;
    }

    // the fight's state boiled down to a number: two machines with the same checksum have the same fight
    [UnmanagedCallersOnly(EntryPoint = "cf_checksum", CallConvs = new[] { typeof(CallConvCdecl) })]
    public static uint Checksum(int fight) => Find(fight)?.Checksum() ?? 0;

    // rollback: save the fight (returns a slot), restore it (with the frame number it was saved at), forget it
    [UnmanagedCallersOnly(EntryPoint = "cf_save", CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int Save(int fight) => Find(fight)?.Save() ?? 0;

    [UnmanagedCallersOnly(EntryPoint = "cf_restore", CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int Restore(int fight, int slot, int frame)
    {
        var session = Find(fight);
        if (session == null)
            return 0;
        if (session.Restore(slot, frame))
            return 1;
        _lastError = $"No saved slot {slot}";
        return 0;
    }

    [UnmanagedCallersOnly(EntryPoint = "cf_forget", CallConvs = new[] { typeof(CallConvCdecl) })]
    public static void Forget(int fight, int slot) => Find(fight)?.Forget(slot);

    // the name fighter.json gives one of a player's animations ("jab", "hit-high-hard"), as UTF-8 into the
    // buffer, so Unreal can find its own animation for it. Returns the length, 0 if there's no such animation.
    [UnmanagedCallersOnly(EntryPoint = "cf_animation_name", CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int AnimationName(int fight, int player, int anim, byte* buffer, int size)
    {
        var session = Find(fight);
        if (session == null)
            return 0;
        if (player != 1 && player != 2)
        {
            _lastError = $"There's no player {player}";
            return 0;
        }
        var name = session.AnimationName(player, anim);
        if (name.Length == 0)
            _lastError = $"Player {player} has no animation {anim}";
        return CopyOut(name, buffer, size);
    }

    // why the last call failed, as UTF-8 into the buffer. Returns the length (without the terminator).
    [UnmanagedCallersOnly(EntryPoint = "cf_last_error", CallConvs = new[] { typeof(CallConvCdecl) })]
    public static int LastError(byte* buffer, int size) => CopyOut(_lastError, buffer, size);

    // text out to C: as much as fits, always terminated. With no buffer it just says how long the text is.
    private static int CopyOut(string text, byte* buffer, int size)
    {
        var bytes = Encoding.UTF8.GetBytes(text);
        if (buffer == null || size <= 0)
            return bytes.Length;
        int count = Math.Min(bytes.Length, size - 1);
        bytes.AsSpan(0, count).CopyTo(new Span<byte>(buffer, size));
        buffer[count] = 0;
        return count;
    }
}
