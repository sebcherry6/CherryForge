namespace CherryForge.Net;

// Where Live Fire rooms come from: Epic Online Services (online, crossplay between stores) or the
// CherryForge room server (your own network, or testing). The screens only ever talk to this.
//
// The host of a room is P1 and whoever joins is P2. Each method can be called from any thread; what
// comes back is a link the game uses once a tick from its own thread.
public interface IRoomService : IDisposable
{
    // shown on the Live Fire menu
    string Name { get; }

    // once a tick, on the game's thread - Epic needs ticking to get anything done
    void Update();

    // makes a room and waits in it. Public rooms show in everyone's open rooms list; private ones
    // can only be joined with the code.
    Task<RoomConnection> HostAsync(string name, bool isPublic, CancellationToken token);

    // joins the room with this code. Throws RoomException with a reason a player can read.
    Task<RoomConnection> JoinAsync(string code, string name, CancellationToken token);

    // public rooms still waiting for a second player
    Task<IReadOnlyList<RoomInfo>> ListAsync(CancellationToken token);
}

public sealed record RoomConnection(string Code, INetLink Link, bool Host);

public sealed record RoomInfo(string Code, string? Name, int Players);

// something went wrong in a way worth telling the player ("there's no room with that code")
public sealed class RoomException(string message) : Exception(message);

// room codes: four letters, no I or O so nobody mixes them up with 1 and 0
public static class RoomCodes
{
    public const string Letters = "ABCDEFGHJKLMNPQRSTUVWXYZ";

    public static string New() =>
        string.Create(4, 0, (span, _) =>
        {
            for (int i = 0; i < span.Length; i++)
                span[i] = Letters[Random.Shared.Next(Letters.Length)];
        });

    public static string Clean(string code) => code.Trim().ToUpperInvariant();
}
