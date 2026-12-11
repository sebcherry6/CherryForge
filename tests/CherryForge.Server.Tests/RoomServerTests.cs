using System.Net.Http.Json;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace CherryForge.Server.Tests;

// The room server, running in memory: making rooms, listing them, and passing messages between the two
// players in a room.
public class RoomServerTests : IClassFixture<WebApplicationFactory<Program>>
{
    private static readonly TimeSpan Wait = TimeSpan.FromSeconds(5);
    private readonly WebApplicationFactory<Program> _factory;

    public RoomServerTests(WebApplicationFactory<Program> factory) => _factory = factory;

    private sealed record Room(string Code, string? Name, int Players);

    private async Task<string> NewRoom(string name = "Seb", bool isPublic = true)
    {
        var response = await _factory.CreateClient().PostAsJsonAsync("/rooms", new { name, @public = isPublic });
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<Room>())!.Code;
    }

    private async Task<WebSocket> Connect(string code, bool host, string name)
    {
        var client = _factory.Server.CreateWebSocketClient();
        var uri = new Uri(_factory.Server.BaseAddress, $"rooms/{code}/ws?role={(host ? "host" : "guest")}&name={name}");
        return await client.ConnectAsync(new UriBuilder(uri) { Scheme = "ws" }.Uri, CancellationToken.None);
    }

    private static async Task<(WebSocketMessageType Type, byte[] Data)> Receive(WebSocket socket)
    {
        using var timeout = new CancellationTokenSource(Wait);
        var buffer = new byte[4096];
        var result = await socket.ReceiveAsync(buffer, timeout.Token);
        return (result.MessageType, buffer[..result.Count]);
    }

    private static async Task<string?> ServerSays(WebSocket socket)
    {
        var (type, data) = await Receive(socket);
        Assert.Equal(WebSocketMessageType.Text, type);
        using var json = JsonDocument.Parse(data);
        return json.RootElement.GetProperty("type").GetString();
    }

    [Fact]
    public async Task It_says_its_alive()
    {
        Assert.Equal("ok", await _factory.CreateClient().GetStringAsync("/health"));
    }

    [Fact]
    public async Task A_new_room_gets_four_letters_that_are_easy_to_read()
    {
        var code = await NewRoom();
        Assert.Matches("^[A-HJ-NP-Z]{4}$", code);
    }

    [Fact]
    public async Task A_public_room_shows_up_while_someone_is_waiting_in_it()
    {
        var code = await NewRoom("Waiting");
        var http = _factory.CreateClient();
        Assert.DoesNotContain((await http.GetFromJsonAsync<List<Room>>("/rooms"))!, r => r.Code == code);

        using var host = await Connect(code, host: true, "Seb");
        await Task.Delay(100);
        Assert.Contains((await http.GetFromJsonAsync<List<Room>>("/rooms"))!, r => r.Code == code);

        using var guest = await Connect(code, host: false, "Kai");
        await ServerSays(host);
        Assert.DoesNotContain((await http.GetFromJsonAsync<List<Room>>("/rooms"))!, r => r.Code == code);
    }

    [Fact]
    public async Task A_private_room_never_shows_up()
    {
        var code = await NewRoom("Secret", isPublic: false);
        using var host = await Connect(code, host: true, "Seb");
        await Task.Delay(100);
        Assert.DoesNotContain((await _factory.CreateClient().GetFromJsonAsync<List<Room>>("/rooms"))!, r => r.Code == code);
    }

    [Fact]
    public async Task Messages_go_from_one_player_to_the_other_both_ways()
    {
        var code = await NewRoom();
        using var host = await Connect(code, host: true, "Seb");
        using var guest = await Connect(code, host: false, "Kai");
        Assert.Equal("peer-joined", await ServerSays(guest));
        Assert.Equal("peer-joined", await ServerSays(host));

        await host.SendAsync(new byte[] { 1, 2, 3 }, WebSocketMessageType.Binary, true, CancellationToken.None);
        var (type, data) = await Receive(guest);
        Assert.Equal(WebSocketMessageType.Binary, type);
        Assert.Equal(new byte[] { 1, 2, 3 }, data);

        await guest.SendAsync(new byte[] { 9 }, WebSocketMessageType.Binary, true, CancellationToken.None);
        Assert.Equal(new byte[] { 9 }, (await Receive(host)).Data);
    }

    [Fact]
    public async Task When_one_leaves_the_other_is_told()
    {
        var code = await NewRoom();
        using var host = await Connect(code, host: true, "Seb");
        using var guest = await Connect(code, host: false, "Kai");
        await ServerSays(guest);
        await ServerSays(host);

        await guest.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
        Assert.Equal("peer-left", await ServerSays(host));
    }

    [Fact]
    public async Task A_code_that_doesnt_exist_is_turned_away()
    {
        using var socket = await Connect("ZZZZ", host: false, "Kai");
        Assert.Equal("no-room", await ServerSays(socket));
    }

    [Fact]
    public async Task A_third_player_is_turned_away()
    {
        var code = await NewRoom();
        using var host = await Connect(code, host: true, "Seb");
        using var guest = await Connect(code, host: false, "Kai");
        using var third = await Connect(code, host: false, "Rae");
        Assert.Equal("room-full", await ServerSays(third));
    }

    [Fact]
    public void Empty_rooms_are_swept_away_after_a_while()
    {
        var time = new TestTime();
        var rooms = new RoomRegistry(time);
        var room = rooms.Create("Old", true);
        Assert.Equal(0, rooms.Sweep(TimeSpan.FromMinutes(10)));

        time.Now += TimeSpan.FromMinutes(11);
        Assert.Equal(1, rooms.Sweep(TimeSpan.FromMinutes(10)));
        Assert.Null(rooms.Find(room.Code));
    }

    [Fact]
    public void Names_are_kept_short_and_printable()
    {
        Assert.Equal("Seb", RoomRegistry.CleanName("  Seb\n "));
        Assert.Equal(16, RoomRegistry.CleanName(new string('x', 40))!.Length);
        Assert.Null(RoomRegistry.CleanName("   "));
    }

    private sealed class TestTime : TimeProvider
    {
        public DateTimeOffset Now = new(2026, 12, 11, 12, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }
}
