using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Security.Cryptography;

namespace CherryForge.Server;

// Every room on the server. A room is a four-letter code with up to eight seats: seat 0 is the host, the
// rest fill up as people join. Kept in memory: if the server restarts, everyone just makes a new room.
public sealed class RoomRegistry
{
    // no I, O, 0 or 1 - nothing that's easy to misread off a friend's screen
    private const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ";

    public const int MostSeats = 8;

    private readonly ConcurrentDictionary<string, Room> _rooms = new();
    private readonly TimeProvider _time;

    public RoomRegistry(TimeProvider? time = null) => _time = time ?? TimeProvider.System;

    public int Count => _rooms.Count;

    public Room Create(string? name, bool isPublic, int seats = 2, bool tournament = false, bool ranked = false)
    {
        seats = Math.Clamp(seats, 2, MostSeats);
        while (true)
        {
            var code = string.Concat(Enumerable.Range(0, 4).Select(_ => Letters[RandomNumberGenerator.GetInt32(Letters.Length)]));
            var room = new Room(code, Clean(name), isPublic, seats, tournament, _time.GetUtcNow()) { Ranked = ranked && !tournament };
            if (_rooms.TryAdd(code, room))
                return room;
        }
    }

    public Room? Find(string code) => _rooms.TryGetValue(code.ToUpperInvariant(), out var room) ? room : null;

    // rooms anyone can see and join: public, with the host in and a seat free
    public IEnumerable<Room> Open() =>
        _rooms.Values.Where(r => r.IsPublic && r.HostPresent && r.Players < r.SeatCount).OrderBy(r => r.Created);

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

    // names are shown on everyone else's screen, so keep them short and printable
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
    private readonly Seat?[] _seats;

    public Room(string code, string? name, bool isPublic, int seats, bool tournament, DateTimeOffset created)
    {
        Code = code;
        Name = name;
        IsPublic = isPublic;
        Tournament = tournament;
        Created = created;
        LastActive = created;
        _seats = new Seat?[seats];
    }

    public string Code { get; }
    public string? Name { get; }
    public bool IsPublic { get; }
    public bool Tournament { get; }
    public bool Ranked { get; init; }
    public DateTimeOffset Created { get; }
    public DateTimeOffset LastActive { get; internal set; }
    public int SeatCount => _seats.Length;

    internal readonly object Gate = new();

    public int Players
    {
        get
        {
            lock (Gate)
                return _seats.Count(s => s != null);
        }
    }

    public bool HostPresent
    {
        get
        {
            lock (Gate)
                return _seats[0] != null;
        }
    }

    public string? HostName
    {
        get
        {
            lock (Gate)
                return _seats[0]?.Name;
        }
    }

    // sits someone down: seat 0 for the host, the first free one for anyone else. -1 if there's no seat.
    internal int TakeSeat(WebSocket socket, string name, bool host)
    {
        lock (Gate)
        {
            if (host)
            {
                if (_seats[0] != null)
                    return -1;
                _seats[0] = new Seat(socket, name);
                return 0;
            }
            for (int i = 1; i < _seats.Length; i++)
            {
                if (_seats[i] == null)
                {
                    _seats[i] = new Seat(socket, name);
                    return i;
                }
            }
            return -1;
        }
    }

    internal void FreeSeat(int seat)
    {
        lock (Gate)
            _seats[seat] = null;
    }

    internal Seat? SeatAt(int seat)
    {
        lock (Gate)
            return seat >= 0 && seat < _seats.Length ? _seats[seat] : null;
    }

    // everyone sat down, with their seat numbers
    internal List<(int Seat, Seat Who)> Seated()
    {
        lock (Gate)
            return _seats.Select((s, i) => (i, s)).Where(x => x.s != null).Select(x => (x.i, x.s!)).ToList();
    }
}

// one player's socket, and a lock so only one message goes down it at a time
internal sealed class Seat(WebSocket socket, string name)
{
    public WebSocket Socket { get; } = socket;
    public string Name { get; } = name;
    public SemaphoreSlim Sending { get; } = new(1, 1);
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
