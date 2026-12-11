namespace CherryForge.Net;

// A connection to the other player: whole messages in, whole messages out, in order but not
// guaranteed to arrive (the netcode sends everything it needs more than once). The room server
// relays them over a WebSocket; the tests use a pretend network in memory.
public interface INetLink
{
    // still connected to the server (or the pretend network)
    bool Connected { get; }

    // the other player's on the other end
    bool PeerPresent { get; }

    void Send(byte[] message);

    bool TryReceive(out byte[] message);
}
