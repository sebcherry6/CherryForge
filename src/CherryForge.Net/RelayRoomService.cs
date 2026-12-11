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

    public async Task<RoomConnection> HostAsync(string name, bool isPublic, CancellationToken token)
    {
        using var client = new RoomClient(_server);
        var code = await Reach(() => client.CreateRoomAsync(name, isPublic, token)).ConfigureAwait(false);
        var link = await Reach(() => WebSocketLink.ConnectAsync(client.SocketFor(code, host: true, name), token)).ConfigureAwait(false);
        return new RoomConnection(code, link, Host: true);
    }

    public async Task<RoomConnection> JoinAsync(string code, string name, CancellationToken token)
    {
        code = RoomCodes.Clean(code);
        using var client = new RoomClient(_server);
        var link = await Reach(() => WebSocketLink.ConnectAsync(client.SocketFor(code, host: false, name), token)).ConfigureAwait(false);

        // the server says straight away if the code's wrong or the room's full
        for (int i = 0; i < 30 && link.Connected && !link.PeerPresent && link.Error == null; i++)
            await Task.Delay(100, token).ConfigureAwait(false);
        if (link.Error != null || !link.PeerPresent)
        {
            var reason = link.Error ?? "Nobody's in that room";
            link.Dispose();
            throw new RoomException(reason);
        }
        return new RoomConnection(code, link, Host: false);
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
