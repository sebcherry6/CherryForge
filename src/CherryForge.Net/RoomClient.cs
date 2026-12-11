using System.Net.Http.Json;

namespace CherryForge.Net;

// Talks to the room server over HTTP: make a room, list the open ones, and work out the address to connect
// a RoomSocket to.
public sealed class RoomClient : IDisposable
{
    private readonly HttpClient _http;

    public RoomClient(Uri server)
    {
        Server = server;
        _http = new HttpClient { BaseAddress = server, Timeout = TimeSpan.FromSeconds(8) };
    }

    public Uri Server { get; }

    public async Task<string> CreateRoomAsync(string name, RoomOptions options, CancellationToken token)
    {
        var request = new CreateRoom(name, options.Public, options.MaxPlayers, options.Tournament, options.Ranked);
        var response = await _http.PostAsJsonAsync("rooms", request, token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var room = await response.Content.ReadFromJsonAsync<ServerRoom>(token).ConfigureAwait(false);
        return room?.Code ?? throw new RoomException("The room server didn't give a room code");
    }

    public async Task<IReadOnlyList<RoomInfo>> ListRoomsAsync(CancellationToken token)
    {
        var rooms = await _http.GetFromJsonAsync<List<ServerRoom>>("rooms", token).ConfigureAwait(false) ?? new();
        return rooms.Select(r => new RoomInfo(r.Code, r.Name, r.Players, r.Seats, r.Tournament, r.Ranked)).ToList();
    }

    // ws:// (or wss:// for an https server) .../rooms/CODE/ws?role=host&name=...
    public Uri SocketFor(string code, bool host, string name)
    {
        var builder = new UriBuilder(new Uri(Server, $"rooms/{Uri.EscapeDataString(code.ToUpperInvariant())}/ws"))
        {
            Scheme = Server.Scheme == "https" ? "wss" : "ws",
            Query = $"role={(host ? "host" : "guest")}&name={Uri.EscapeDataString(name)}"
        };
        return builder.Uri;
    }

    public void Dispose() => _http.Dispose();

    private sealed record CreateRoom(string Name, bool Public, int Seats, bool Tournament, bool Ranked);
    private sealed record ServerRoom(string Code, string? Name, int Players, int Seats, bool Tournament, bool Ranked);
}
