namespace CherryForge.Net;

// Live Fire through a CherryForge room server (src/CherryForge.Server): handy on your own network, for
// testing two copies of the game on one PC, or if Epic's ever unavailable.
public sealed class RelayRoomService : IRoomService
{
    private readonly Uri _server;

    public RelayRoomService(string address)
    {
        address = address.Trim();
        if (!address.Contains("://"))
            address = "http://" + address;
        if (!address.EndsWith('/'))
            address += "/";
        _server = new Uri(address);
        Name = $"ROOM SERVER {_server.Authority}";
    }

    public string Name { get; }

    public void Update()
    {
        // the WebSocket runs on its own tasks
    }

    public async Task<RoomConnection> HostAsync(string name, RoomOptions options, CancellationToken token)
    {
        using var client = new RoomClient(_server);
        var code = await Reach(() => client.CreateRoomAsync(name, options, token)).ConfigureAwait(false);
        var room = await Reach(() => RoomSocket.ConnectAsync(client.SocketFor(code, host: true, name), token)).ConfigureAwait(false);
        return new RoomConnection(code, room, options);
    }

    public async Task<RoomConnection> JoinAsync(string code, string name, CancellationToken token)
    {
        code = RoomCodes.Clean(code);
        using var client = new RoomClient(_server);
        // the list says what kind of room it is; a private room isn't on it, so it's taken as a duel
        // until the host's hello says otherwise
        var info = (await Reach(() => client.ListRoomsAsync(token)).ConfigureAwait(false)).FirstOrDefault(r => r.Code == code);
        var room = await Reach(() => RoomSocket.ConnectAsync(client.SocketFor(code, host: false, name), token)).ConfigureAwait(false);
        var options = info == null
            ? RoomOptions.Duel(false)
            : new RoomOptions(true, info.Tournament, info.MaxPlayers, info.Ranked);
        return new RoomConnection(code, room, options);
    }

    public async Task<IReadOnlyList<RoomInfo>> ListAsync(CancellationToken token)
    {
        using var client = new RoomClient(_server);
        return await Reach(() => client.ListRoomsAsync(token)).ConfigureAwait(false);
    }

    // turns "connection refused" and friends into something a player can read
    private async Task<T> Reach<T>(Func<Task<T>> call)
    {
        try
        {
            return await call().ConfigureAwait(false);
        }
        catch (Exception e) when (e is HttpRequestException or System.Net.WebSockets.WebSocketException)
        {
            throw new RoomException($"Can't reach the room server at {_server.Authority}");
        }
    }

    public void Dispose()
    {
    }
}
