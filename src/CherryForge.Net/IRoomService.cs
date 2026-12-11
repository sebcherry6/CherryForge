namespace CherryForge.Net;

// Where Live Fire rooms come from: Epic Online Services (online, crossplay between stores) or the
// CherryForge room server (your own network, or testing). The screens only ever talk to this.
//
// Each method can be called from any thread; the room that comes back is used once a tick from the game's
// own thread.
public interface IRoomService : IDisposable
{
    // shown on the Live Fire menu
    string Name { get; }

    // once a tick, on the game's thread - Epic needs ticking to get anything done
    void Update();

    // makes a room and waits in it as its host. Public rooms show in everyone's open rooms list; private
    // ones can only be joined with the code.
    Task<RoomConnection> HostAsync(string name, RoomOptions options, CancellationToken token);

    // joins the room with this code. Throws RoomException with a reason a player can read.
    Task<RoomConnection> JoinAsync(string code, string name, CancellationToken token);

    // public rooms with space in them
    Task<IReadOnlyList<RoomInfo>> ListAsync(CancellationToken token);

    // records and the leaderboard, if this network keeps them (Epic does; a room server doesn't)
    IRankings? Rankings => null;
}

// a duel is 2 players; a tournament up to 8. Ranked duels (what Quick Match makes) move your rating.
public sealed record RoomOptions(bool Public, bool Tournament, int MaxPlayers, bool Ranked = false)
{
    public const int MostPlayers = 8;

    public static RoomOptions Duel(bool isPublic) => new(isPublic, false, 2);
    public static RoomOptions RankedDuel() => new(true, false, 2, Ranked: true);
    public static RoomOptions Bracket(bool isPublic, int players = MostPlayers) => new(isPublic, true, Math.Clamp(players, 2, MostPlayers));
}

public sealed record RoomConnection(string Code, INetRoom Room, RoomOptions Options);

public sealed record RoomInfo(string Code, string? Name, int Players, int MaxPlayers, bool Tournament, bool Ranked = false);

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
