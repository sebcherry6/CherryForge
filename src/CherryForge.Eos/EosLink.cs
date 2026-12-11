#if EOS_SDK
#nullable enable
using System;
using System.Collections.Generic;
using CherryForge.Net;
using Epic.OnlineServices;

namespace CherryForge.Eos;

// The other player in an Epic room. Packets come in through the service's Update and go out as P2P
// packets; who's in the room comes from the lobby's member notifications. Only ever used on the game's
// thread.
internal sealed class EosLink : INetLink, IDisposable
{
    private readonly EosRoomService _service;
    private readonly Queue<byte[]> _incoming = new();

    public EosLink(EosRoomService service, string lobbyId, bool host, ProductUserId? peer, string? peerName)
    {
        _service = service;
        LobbyId = lobbyId;
        Host = host;
        Peer = peer;
        PeerName = peerName;
    }

    public string LobbyId { get; }
    public bool Host { get; }
    public ProductUserId? Peer { get; private set; }

    public bool Connected { get; private set; } = true;
    public bool PeerPresent => Connected && Peer != null;
    public string? PeerName { get; private set; }
    public string? Error { get; private set; }

    public void Send(byte[] message)
    {
        if (PeerPresent)
            _service.SendTo(Peer!, message);
    }

    public bool TryReceive(out byte[] message) => _incoming.TryDequeue(out message!);

    internal void Deliver(ProductUserId from, byte[] data)
    {
        if (Connected && Peer != null && from == Peer)
            _incoming.Enqueue(data);
    }

    internal void PeerArrived(ProductUserId who)
    {
        Peer = who;
        PeerName = null; // their hello says
        _incoming.Clear();
    }

    internal void PeerLeft()
    {
        Peer = null;
        _incoming.Clear();
    }

    internal void Close(string? reason)
    {
        if (!Connected)
            return;
        Connected = false;
        Error ??= reason;
    }

    public void Dispose()
    {
        if (Connected)
            _service.LeaveLater(this);
        Connected = false;
    }
}
#endif
