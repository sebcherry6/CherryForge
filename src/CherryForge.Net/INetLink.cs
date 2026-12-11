namespace CherryForge.Net;

// A connection to the other player: whole messages in, whole messages out, in order but not
// guaranteed to arrive (the netcode sends everything it needs more than once). Epic Online Services
// carries them peer to peer (relayed when routers get in the way), the room server relays them over a
// WebSocket, and the tests use a pretend network in memory.
public interface INetLink
{
    // still in the room (or on the pretend network)
    bool Connected { get; }

    // the other player's on the other end
    bool PeerPresent { get; }

    // their name, if the network knows it (the lobby's hello message says it either way)
    string? PeerName => null;

    // why the link closed, if there's a reason worth showing
    string? Error => null;

    void Send(byte[] message);

    bool TryReceive(out byte[] message);
}
