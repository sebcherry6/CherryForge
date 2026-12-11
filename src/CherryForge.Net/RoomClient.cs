using System.Net.Http.Json;

namespace CherryForge.Net;

// Talks to the room server over HTTP: make a room, list the open ones, and work out the address to connect
// a WebSocketLink to. The host of a room is P1, whoever joins is P2.
public sealed class RoomClient : IDisposable
{
    private readonly HttpClient _http;

    public RoomClient(Uri server)
    {
        Server = server;
        _http = new HttpClient { BaseAddress = server, Timeout = TimeSpan.FromSeconds(8) };
    }

    public Uri Server { get; }

    public async Task<string> CreateRoomAsync(string name, bool isPublic, CancellationToken token)
    {
        var response = await _http.PostAsJsonAsync("rooms", new CreateRoom(name, isPublic), token).ConfigureAwait(false);
        response.EnsureSuccessStatusCode();
        var room = await response.Content.ReadFromJsonAsync<RoomInfo>(token).ConfigureAwait(false);
        return room?.Code ?? throw new InvalidOperationException("The server didn't give a room code");
    }

    public async Task<IReadOnlyList<RoomInfo>> ListRoomsAsync(CancellationToken token) =>
        await _http.GetFromJsonAsync<List<RoomInfo>>("rooms", token).ConfigureAwait(false) ?? new List<RoomInfo>();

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

    private sealed record CreateRoom(string Name, bool Public);
}

public sealed record RoomInfo(string Code, string? Name, int Players);
