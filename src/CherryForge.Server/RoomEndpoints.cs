using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace CherryForge.Server;

// The whole API:
//   GET  /health                  - "ok", for whatever's hosting it
//   POST /rooms                   - { name, public, seats, tournament, ranked } -> the room, as listed below
//   GET  /rooms                   - the public rooms with the host in and a seat free
//   GET  /rooms/{code}/ws?role=host|guest&name=...  - the WebSocket for a room
//
// A socket that's already gone (the player's connection dropped) is just skipped - never an error.
//
// On the socket, everything binary starts with a seat number. From a player it's who the message is for
// (255 = everyone else); the server swaps it for who it's from and passes it on. The server's own news is
// text (JSON with a "type"):
//   welcome {seat, members:[{seat,name}]}   you're in, and who's already here
//   joined {seat, name} / left {seat}        someone came or went
//   closed                                   the host left, so the room's gone
//   no-room / room-full                      couldn't get in
public static class RoomEndpoints
{
    public const byte Everyone = 255;

    public static void MapRoomEndpoints(this WebApplication app)
    {
        app.MapGet("/health", () => Results.Text("ok"));

        app.MapPost("/rooms", (CreateRoomRequest? request, RoomRegistry rooms) =>
        {
            var room = rooms.Create(request?.Name, request?.Public ?? true, request?.Seats ?? 2, request?.Tournament ?? false, request?.Ranked ?? false);
            return Results.Ok(Describe(room));
        });

        app.MapGet("/rooms", (RoomRegistry rooms) => Results.Ok(rooms.Open().Take(50).Select(Describe)));

        app.Map("/rooms/{code}/ws", async (string code, HttpContext context, RoomRegistry rooms, ILogger<Room> log) =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
                return Results.BadRequest("Connect with a WebSocket");

            bool host = context.Request.Query["role"] == "host";
            var name = RoomRegistry.CleanName(context.Request.Query["name"]) ?? (host ? "Host" : "Fighter");
            using var socket = await context.WebSockets.AcceptWebSocketAsync();

            var room = rooms.Find(code);
            // nobody joins a room before its host is in it
            if (room == null || (!host && !room.HostPresent))
            {
                await Tell(socket, null, new { type = "no-room" });
                await Close(socket);
                return Results.Empty;
            }

            int seat = room.TakeSeat(socket, name, host);
            if (seat < 0)
            {
                await Tell(socket, null, new { type = "room-full" });
                await Close(socket);
                return Results.Empty;
            }
            rooms.Touch(room);
            log.LogInformation("{Name} sat in seat {Seat} of room {Code}", name, seat, room.Code);

            var others = room.Seated().Where(s => s.Seat != seat).ToList();
            await Tell(socket, room.SeatAt(seat)!.Sending, new
            {
                type = "welcome",
                seat,
                members = others.Select(o => new { seat = o.Seat, name = o.Who.Name })
            });
            foreach (var other in others)
                await Tell(other.Who.Socket, other.Who.Sending, new { type = "joined", seat, name });

            await Relay(room, socket, seat, rooms);

            // gone: free the seat and tell everyone. The host going closes the room.
            room.FreeSeat(seat);
            rooms.Touch(room);
            var left = room.Seated();
            if (seat == 0)
            {
                foreach (var other in left)
                {
                    await Tell(other.Who.Socket, other.Who.Sending, new { type = "closed" });
                    // their own handler's still reading, so only close our side
                    await CloseOutput(other.Who.Socket);
                }
                rooms.Remove(room);
            }
            else
            {
                foreach (var other in left)
                    await Tell(other.Who.Socket, other.Who.Sending, new { type = "left", seat });
                if (room.Players == 0)
                    rooms.Remove(room);
            }
            log.LogInformation("{Name} left room {Code}", name, room.Code);
            return Results.Empty;
        });
    }

    private static RoomResponse Describe(Room room) =>
        new(room.Code, room.Name ?? room.HostName, room.Players, room.SeatCount, room.Tournament, room.Ranked);

    // everything from this socket goes on to whoever it's for, until it closes
    private static async Task Relay(Room room, WebSocket socket, int seat, RoomRegistry rooms)
    {
        var buffer = new byte[16 * 1024];
        try
        {
            while (socket.State == WebSocketState.Open)
            {
                int length = 0;
                ValueWebSocketReceiveResult result;
                do
                {
                    if (length >= buffer.Length)
                    {
                        if (buffer.Length >= 256 * 1024)
                            return; // nothing the game sends is anywhere near this big
                        Array.Resize(ref buffer, buffer.Length * 2);
                    }
                    result = await socket.ReceiveAsync(buffer.AsMemory(length), CancellationToken.None);
                    length += result.Count;
                }
                while (!result.EndOfMessage && result.MessageType != WebSocketMessageType.Close);

                if (result.MessageType == WebSocketMessageType.Close)
                    break;
                if (result.MessageType != WebSocketMessageType.Binary || length < 1)
                    continue;

                int to = buffer[0];
                buffer[0] = (byte)seat; // now it says who it's from
                var message = buffer.AsMemory(0, length);
                if (to == Everyone)
                {
                    foreach (var other in room.Seated().Where(s => s.Seat != seat))
                        await Pass(other.Who, message);
                }
                else if (to != seat && room.SeatAt(to) is { } target)
                    await Pass(target, message);
                rooms.Touch(room);
            }
        }
        catch (Exception e) when (e is WebSocketException or IOException or ObjectDisposedException)
        {
        }
        finally
        {
            await Close(socket);
        }
    }

    private static async Task Pass(Seat to, ReadOnlyMemory<byte> message)
    {
        if (to.Socket.State != WebSocketState.Open)
            return;
        await to.Sending.WaitAsync();
        try
        {
            await to.Socket.SendAsync(message, WebSocketMessageType.Binary, true, CancellationToken.None);
        }
        catch (Exception e) when (e is WebSocketException or IOException or ObjectDisposedException)
        {
        }
        finally
        {
            to.Sending.Release();
        }
    }

    private static async Task Tell(WebSocket socket, SemaphoreSlim? gate, object message)
    {
        var json = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(message));
        if (gate != null)
            await gate.WaitAsync();
        try
        {
            if (socket.State == WebSocketState.Open)
                await socket.SendAsync(json, WebSocketMessageType.Text, true, CancellationToken.None);
        }
        catch (Exception e) when (e is WebSocketException or IOException or ObjectDisposedException)
        {
        }
        finally
        {
            gate?.Release();
        }
    }

    private static async Task CloseOutput(WebSocket socket)
    {
        try
        {
            if (socket.State == WebSocketState.Open)
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "room closed", CancellationToken.None);
        }
        catch (Exception e) when (e is WebSocketException or IOException or ObjectDisposedException)
        {
        }
    }

    private static async Task Close(WebSocket socket)
    {
        try
        {
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
        }
        catch (Exception e) when (e is WebSocketException or IOException or ObjectDisposedException)
        {
        }
    }
}

public sealed record CreateRoomRequest(string? Name, bool Public = true, int Seats = 2, bool Tournament = false, bool Ranked = false);
public sealed record RoomResponse(string Code, string? Name, int Players, int Seats, bool Tournament, bool Ranked);
