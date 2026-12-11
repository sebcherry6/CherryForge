using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Security.Cryptography;

namespace CherryForge.Server;

// Every room on the server. A room is a four-letter code with up to two sockets in it - the host (P1)
// and whoever joins (P2). Kept in memory: if the server restarts, everyone just makes a new room.
public sealed class RoomRegistry
{
    // no I, O, 0 or 1 - nothing that's easy to misread off a friend's screen
    private const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ";

    private readonly ConcurrentDictionary<string, Room> _rooms = new();
    private readonly TimeProvider _time;

    public RoomRegistry(TimeProvider? time = null) => _time = time ?? TimeProvider.System;

    public int Count => _rooms.Count;

    public Room Create(string? name, bool isPublic)
    {
        while (true)
        {
            var code = string.Concat(Enumerable.Range(0, 4).Select(_ => Letters[RandomNumberGenerator.GetInt32(Letters.Length)]));
            var room = new Room(code, Clean(name), isPublic, _time.GetUtcNow());
            if (_rooms.TryAdd(code, room))
                return room;
        }
    }

    public Room? Find(string code) => _rooms.TryGetValue(code.ToUpperInvariant(), out var room) ? room : null;

    // rooms anyone can see and join: public, with someone waiting in them and a space free
    public IEnumerable<Room> Open() =>
        _rooms.Values.Where(r => r.IsPublic && r.Host != null && r.Guest == null).OrderBy(r => r.Created);

    // empty rooms, and rooms nobody's come back to, go after a while
    public int Sweep(TimeSpan emptyFor)
    {
        var now = _time.GetUtcNow();
        int removed = 0;
        foreach (var room in _rooms.Values)
        {
            if (room.Players == 0 && now - room.LastActive > emptyFor && _rooms.TryRemove(room.Code, out _))
                removed++;
        }
        return removed;
    }

    public void Remove(Room room) => _rooms.TryRemove(room.Code, out _);

    internal void Touch(Room room) => room.LastActive = _time.GetUtcNow();

    // names are shown on the other player's screen, so keep them short and printable
    private static string? Clean(string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
            return null;
        var clean = new string(name.Where(c => c >= ' ' && c < 127).Take(16).ToArray()).Trim();
        return clean.Length == 0 ? null : clean;
    }

    public static string? CleanName(string? name) => Clean(name);
}

public sealed class Room
{
    public Room(string code, string? name, bool isPublic, DateTimeOffset created)
    {
        Code = code;
        Name = name;
        IsPublic = isPublic;
        Created = created;
        LastActive = created;
    }

    public string Code { get; }
    public string? Name { get; }
    public bool IsPublic { get; }
    public DateTimeOffset Created { get; }
    public DateTimeOffset LastActive { get; internal set; }

    public WebSocket? Host { get; internal set; }
    public string? HostName { get; internal set; }
    public WebSocket? Guest { get; internal set; }
    public string? GuestName { get; internal set; }

    // one message at a time down each socket
    internal SemaphoreSlim HostSend { get; } = new(1, 1);
    internal SemaphoreSlim GuestSend { get; } = new(1, 1);

    public int Players => (Host != null ? 1 : 0) + (Guest != null ? 1 : 0);

    internal readonly object Gate = new();
}

// tidies up empty rooms every minute
public sealed class RoomSweeper(RoomRegistry rooms, IConfiguration config, ILogger<RoomSweeper> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var emptyFor = TimeSpan.FromMinutes(config.GetValue("Rooms:EmptyRoomMinutes", 10));
        using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
        while (await timer.WaitForNextTickAsync(stoppingToken))
        {
            int removed = rooms.Sweep(emptyFor);
            if (removed > 0)
                log.LogInformation("Swept {Count} empty rooms, {Left} left", removed, rooms.Count);
        }
    }
}
