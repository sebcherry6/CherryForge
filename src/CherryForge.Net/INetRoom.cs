using System.Collections.Concurrent;

namespace CherryForge.Net;

// A Live Fire room: up to eight players who can all message each other. A duel room is just a room of
// two. Every player has an id the network gives them (an Epic user id, or a seat on the room server), the
// same on every machine, which is what brackets and fights refer to.
//
// Messages from each member queue up separately, so a fight can read only its opponent's while the
// tournament's news from the host waits its turn.
public interface INetRoom : IDisposable
{
    // still in the room
    bool Connected { get; }

    // why the room went, if there's a reason worth showing
    string? Error { get; }

    string MyId { get; }
    string HostId { get; }
    bool IsHost => MyId == HostId;

    // everyone else in the room, oldest first
    IReadOnlyList<RoomMember> Members { get; }

    bool Has(string id) => Members.Any(m => m.Id == id);

    void Send(string to, byte[] message);

    // to everyone else in the room
    void Broadcast(byte[] message);

    bool TryReceive(string from, out byte[] message);
}

// Name is whatever the network knows (the hello message says it either way)
public sealed record RoomMember(string Id, string? Name);

// The bookkeeping every kind of room shares: who's here and a queue per member. Safe to fill from a
// network thread while the game reads it.
public abstract class NetRoomBase : INetRoom
{
    private readonly object _gate = new();
    private readonly List<RoomMember> _members = new();
    private readonly ConcurrentDictionary<string, ConcurrentQueue<byte[]>> _queues = new();
    private RoomMember[] _snapshot = Array.Empty<RoomMember>();

    public abstract bool Connected { get; }
    public string? Error { get; protected set; }
    public abstract string MyId { get; }
    public abstract string HostId { get; }

    public IReadOnlyList<RoomMember> Members => Volatile.Read(ref _snapshot);

    public bool Has(string id) => _queues.ContainsKey(id);

    public abstract void Send(string to, byte[] message);

    public virtual void Broadcast(byte[] message)
    {
        foreach (var member in Members)
            Send(member.Id, message);
    }

    public bool TryReceive(string from, out byte[] message)
    {
        if (_queues.TryGetValue(from, out var queue) && queue.TryDequeue(out var data))
        {
            message = data;
            return true;
        }
        message = Array.Empty<byte>();
        return false;
    }

    protected void Joined(string id, string? name)
    {
        if (id == MyId)
            return;
        lock (_gate)
        {
            int at = _members.FindIndex(m => m.Id == id);
            if (at >= 0)
            {
                if (name != null)
                    _members[at] = _members[at] with { Name = name };
            }
            else
                _members.Add(new RoomMember(id, name));
            _queues.TryAdd(id, new ConcurrentQueue<byte[]>());
            _snapshot = _members.ToArray();
        }
    }

    protected void Left(string id)
    {
        lock (_gate)
        {
            _members.RemoveAll(m => m.Id == id);
            _queues.TryRemove(id, out _);
            _snapshot = _members.ToArray();
        }
    }

    protected void LeftAll()
    {
        lock (_gate)
        {
            _members.Clear();
            _queues.Clear();
            _snapshot = Array.Empty<RoomMember>();
        }
    }

    // from someone not (or no longer) in the room: dropped
    protected void Deliver(string from, byte[] data)
    {
        if (_queues.TryGetValue(from, out var queue))
            queue.Enqueue(data);
    }

    public abstract void Dispose();
}

// One other member of a room, as the two-player link the rollback netcode wants
public sealed class PeerLink(INetRoom room, string peer) : INetLink
{
    public string Peer { get; } = peer;
    public bool Connected => room.Connected;
    public bool PeerPresent => room.Connected && room.Has(Peer);
    public string? PeerName => room.Members.FirstOrDefault(m => m.Id == Peer)?.Name;
    public string? Error => room.Error;
    public void Send(byte[] message) => room.Send(Peer, message);
    public bool TryReceive(out byte[] message) => room.TryReceive(Peer, out message);
}
