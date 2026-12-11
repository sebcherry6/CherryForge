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

    private sealed record Room(string Code, string? Name, int Players, int Seats, bool Tournament, bool Ranked);

    private async Task<string> NewRoom(string name = "Seb", bool isPublic = true, int seats = 2, bool tournament = false, bool ranked = false)
    {
        var response = await _factory.CreateClient().PostAsJsonAsync("/rooms", new { name, @public = isPublic, seats, tournament, ranked });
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

    private static async Task<JsonElement> ServerSays(WebSocket socket)
    {
        var (type, data) = await Receive(socket);
        Assert.Equal(WebSocketMessageType.Text, type);
        return JsonDocument.Parse(data).RootElement.Clone();
    }

    private static async Task<string?> ServerSaysType(WebSocket socket) =>
        (await ServerSays(socket)).GetProperty("type").GetString();

    private static Task Send(WebSocket socket, params byte[] data) =>
        socket.SendAsync(data, WebSocketMessageType.Binary, true, CancellationToken.None);

    // a host plus guests, all in and told about each other
    private async Task<List<WebSocket>> Fill(string code, int players)
    {
        var sockets = new List<WebSocket> { await Connect(code, host: true, "Host") };
        Assert.Equal("welcome", await ServerSaysType(sockets[0]));
        for (int i = 1; i < players; i++)
        {
            var socket = await Connect(code, host: false, $"P{i}");
            Assert.Equal("welcome", await ServerSaysType(socket));
            foreach (var earlier in sockets)
                Assert.Equal("joined", await ServerSaysType(earlier));
            sockets.Add(socket);
        }
        return sockets;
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
    public async Task A_public_room_shows_up_while_it_has_a_free_seat()
    {
        var code = await NewRoom("Waiting");
        var http = _factory.CreateClient();
        Assert.DoesNotContain((await http.GetFromJsonAsync<List<Room>>("/rooms"))!, r => r.Code == code);

        var sockets = await Fill(code, 1);
        Assert.Contains((await http.GetFromJsonAsync<List<Room>>("/rooms"))!, r => r.Code == code);

        sockets.Add(await Connect(code, host: false, "Kai"));
        await ServerSays(sockets[1]);
        await ServerSays(sockets[0]);
        Assert.DoesNotContain((await http.GetFromJsonAsync<List<Room>>("/rooms"))!, r => r.Code == code);
    }

    [Fact]
    public async Task A_private_room_never_shows_up()
    {
        var code = await NewRoom("Secret", isPublic: false);
        await Fill(code, 1);
        Assert.DoesNotContain((await _factory.CreateClient().GetFromJsonAsync<List<Room>>("/rooms"))!, r => r.Code == code);
    }

    [Fact]
    public async Task A_tournament_room_lists_how_big_it_is()
    {
        var code = await NewRoom("Cup", seats: 8, tournament: true);
        await Fill(code, 3);
        var room = (await _factory.CreateClient().GetFromJsonAsync<List<Room>>("/rooms"))!.Single(r => r.Code == code);
        Assert.Equal((3, 8, true), (room.Players, room.Seats, room.Tournament));
    }

    [Fact]
    public async Task A_ranked_duel_says_so_in_the_list()
    {
        var code = await NewRoom("Quick", ranked: true);
        await Fill(code, 1);
        var room = (await _factory.CreateClient().GetFromJsonAsync<List<Room>>("/rooms"))!.Single(r => r.Code == code);
        Assert.True(room.Ranked);
    }

    [Fact]
    public async Task Joining_says_your_seat_and_whos_already_there()
    {
        var code = await NewRoom(seats: 4);
        var host = await Connect(code, host: true, "Seb");
        Assert.Equal(0, (await ServerSays(host)).GetProperty("seat").GetInt32());

        var guest = await Connect(code, host: false, "Kai");
        var welcome = await ServerSays(guest);
        Assert.Equal(1, welcome.GetProperty("seat").GetInt32());
        var member = welcome.GetProperty("members").EnumerateArray().Single();
        Assert.Equal(("Seb", 0), (member.GetProperty("name").GetString(), member.GetProperty("seat").GetInt32()));

        var joined = await ServerSays(host);
        Assert.Equal(("joined", "Kai"), (joined.GetProperty("type").GetString(), joined.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task A_message_goes_to_the_seat_its_for_and_says_who_sent_it()
    {
        var code = await NewRoom(seats: 3);
        var sockets = await Fill(code, 3);

        await Send(sockets[2], 1, 7, 8); // seat 2 to seat 1
        var (type, data) = await Receive(sockets[1]);
        Assert.Equal(WebSocketMessageType.Binary, type);
        Assert.Equal(new byte[] { 2, 7, 8 }, data);

        await Send(sockets[1], 0, 9); // seat 1 to the host
        Assert.Equal(new byte[] { 1, 9 }, (await Receive(sockets[0])).Data);
    }

    [Fact]
    public async Task A_message_to_everyone_reaches_everyone_else()
    {
        var code = await NewRoom(seats: 4);
        var sockets = await Fill(code, 4);

        await Send(sockets[1], 255, 42);
        foreach (int seat in new[] { 0, 2, 3 })
            Assert.Equal(new byte[] { 1, 42 }, (await Receive(sockets[seat])).Data);
    }

    [Fact]
    public async Task When_a_guest_leaves_everyone_is_told()
    {
        var code = await NewRoom(seats: 3);
        var sockets = await Fill(code, 3);

        await sockets[1].CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
        foreach (int seat in new[] { 0, 2 })
        {
            var left = await ServerSays(sockets[seat]);
            Assert.Equal(("left", 1), (left.GetProperty("type").GetString(), left.GetProperty("seat").GetInt32()));
        }
    }

    [Fact]
    public async Task When_the_host_leaves_the_room_closes()
    {
        var code = await NewRoom(seats: 3);
        var sockets = await Fill(code, 3);

        await sockets[0].CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
        Assert.Equal("closed", await ServerSaysType(sockets[1]));
        Assert.Equal("closed", await ServerSaysType(sockets[2]));

        var late = await Connect(code, host: false, "Late");
        Assert.Equal("no-room", await ServerSaysType(late));
    }

    [Fact]
    public async Task A_code_that_doesnt_exist_is_turned_away()
    {
        using var socket = await Connect("ZZZZ", host: false, "Kai");
        Assert.Equal("no-room", await ServerSaysType(socket));
    }

    [Fact]
    public async Task Nobody_gets_in_before_the_host()
    {
        var code = await NewRoom();
        using var early = await Connect(code, host: false, "Kai");
        Assert.Equal("no-room", await ServerSaysType(early));
    }

    [Fact]
    public async Task Someone_past_the_last_seat_is_turned_away()
    {
        var code = await NewRoom();
        await Fill(code, 2);
        using var third = await Connect(code, host: false, "Rae");
        Assert.Equal("room-full", await ServerSaysType(third));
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
