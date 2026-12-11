#if EOS_SDK
#nullable enable
using System.Collections.Generic;
using CherryForge.Net;
using Epic.OnlineServices;

namespace CherryForge.Eos;

// An Epic room: a lobby whose members message each other directly over P2P. Who's here comes from the
// lobby's member notifications; packets come in through the service's Update. Ids are Epic user ids as
// text, the same on every machine. Only ever used on the game's thread.
internal sealed class EosRoom : NetRoomBase
{
    private readonly EosRoomService _service;
    private readonly Dictionary<string, ProductUserId> _users = new();
    private bool _connected = true;

    public EosRoom(EosRoomService service, string lobbyId, ProductUserId me, ProductUserId owner, bool host)
    {
        _service = service;
        LobbyId = lobbyId;
        Me = me;
        Owner = owner;
        Host = host;
        MyId = me.ToString();
        HostId = owner.ToString();
    }

    public string LobbyId { get; }
    public ProductUserId Me { get; }
    public ProductUserId Owner { get; }
    public bool Host { get; }

    public override bool Connected => _connected;
    public override string MyId { get; }
    public override string HostId { get; }

    public IEnumerable<ProductUserId> Users => _users.Values;

    public bool Contains(ProductUserId who) => _users.ContainsKey(who.ToString());

    public override void Send(string to, byte[] message)
    {
        if (_connected && _users.TryGetValue(to, out var user))
            _service.SendTo(user, message);
    }

    internal void MemberJoined(ProductUserId who, string? name)
    {
        if (who == Me)
            return;
        _users[who.ToString()] = who;
        Joined(who.ToString(), name);
    }

    internal void MemberLeft(ProductUserId who)
    {
        _users.Remove(who.ToString());
        Left(who.ToString());
    }

    internal void Receive(ProductUserId from, byte[] data)
    {
        if (_connected)
            Deliver(from.ToString(), data);
    }

    internal void Close(string? reason)
    {
        if (!_connected)
            return;
        _connected = false;
        Error ??= reason;
        LeftAll();
    }

    public override void Dispose()
    {
        if (_connected)
            _service.LeaveLater(this);
        _connected = false;
    }
}
#endif
