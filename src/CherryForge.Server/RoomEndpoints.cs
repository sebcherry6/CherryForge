using System.Net.WebSockets;
using System.Text;
using System.Text.Json;

namespace CherryForge.Server;

// The whole API:
//   GET  /health                  - "ok", for whatever's hosting it
//   POST /rooms                   - { name, public } -> { code, name, players }
//   GET  /rooms                   - the public rooms with someone waiting
//   GET  /rooms/{code}/ws?role=host|guest&name=...  - the WebSocket for a room
//
// On the socket, binary messages from one player go straight to the other. The server's own news is sent
// as text: {"type":"peer-joined","name":...}, {"type":"peer-left"}, {"type":"no-room"}, {"type":"room-full"}.
public static class RoomEndpoints
{
    public static void MapRoomEndpoints(this WebApplication app)
    {
        app.MapGet("/health", () => Results.Text("ok"));

        app.MapPost("/rooms", (CreateRoomRequest? request, RoomRegistry rooms) =>
        {
            var room = rooms.Create(request?.Name, request?.Public ?? true);
            return Results.Ok(new RoomResponse(room.Code, room.Name, room.Players));
        });

        app.MapGet("/rooms", (RoomRegistry rooms) =>
            Results.Ok(rooms.Open().Take(50).Select(r => new RoomResponse(r.Code, r.Name ?? r.HostName, r.Players))));

        app.Map("/rooms/{code}/ws", async (string code, HttpContext context, RoomRegistry rooms, ILogger<Room> log) =>
        {
            if (!context.WebSockets.IsWebSocketRequest)
                return Results.BadRequest("Connect with a WebSocket");

            bool host = context.Request.Query["role"] == "host";
            var name = RoomRegistry.CleanName(context.Request.Query["name"]) ?? (host ? "P1" : "P2");
            using var socket = await context.WebSockets.AcceptWebSocketAsync();

            var room = rooms.Find(code);
            if (room == null)
            {
                await Tell(socket, null, new { type = "no-room" });
                await Close(socket);
                return Results.Empty;
            }

            WebSocket? other;
            lock (room.Gate)
            {
                if (host ? room.Host != null : room.Guest != null)
                    other = socket; // marker: the seat's taken
                else
                {
                    if (host)
                    {
                        room.Host = socket;
                        room.HostName = name;
                    }
                    else
                    {
                        room.Guest = socket;
                        room.GuestName = name;
                    }
                    other = host ? room.Guest : room.Host;
                }
            }
            if (other == socket)
            {
                await Tell(socket, null, new { type = "room-full" });
                await Close(socket);
                return Results.Empty;
            }
            rooms.Touch(room);
            log.LogInformation("{Name} joined room {Code} as {Role}", name, room.Code, host ? "host" : "guest");

            // both in: tell each who the other is
            if (other != null)
            {
                await Tell(socket, Lock(room, host), new { type = "peer-joined", name = host ? room.GuestName : room.HostName });
                await Tell(other, Lock(room, !host), new { type = "peer-joined", name });
            }

            await Relay(room, socket, host, rooms);

            // gone: free the seat, tell whoever's left, and drop the room if it's empty
            WebSocket? left;
            lock (room.Gate)
            {
                if (host) room.Host = null;
                else room.Guest = null;
                left = host ? room.Guest : room.Host;
            }
            rooms.Touch(room);
            if (left != null)
                await Tell(left, Lock(room, !host), new { type = "peer-left" });
            else if (room.Players == 0)
                rooms.Remove(room);
            log.LogInformation("{Name} left room {Code}", name, room.Code);
            return Results.Empty;
        });
    }

    // the lock for sending down a seat's socket
    private static SemaphoreSlim Lock(Room room, bool host) => host ? room.HostSend : room.GuestSend;

    // everything from this socket goes to the other seat, until it closes
    private static async Task Relay(Room room, WebSocket socket, bool host, RoomRegistry rooms)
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
                if (result.MessageType != WebSocketMessageType.Binary)
                    continue;

                var other = host ? room.Guest : room.Host;
                if (other is not { State: WebSocketState.Open })
                    continue;
                var gate = Lock(room, !host);
                await gate.WaitAsync();
                try
                {
                    await other.SendAsync(buffer.AsMemory(0, length), WebSocketMessageType.Binary, true, CancellationToken.None);
                }
                catch (WebSocketException)
                {
                }
                finally
                {
                    gate.Release();
                }
                rooms.Touch(room);
            }
        }
        catch (WebSocketException)
        {
        }
        finally
        {
            await Close(socket);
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
        catch (WebSocketException)
        {
        }
        finally
        {
            gate?.Release();
        }
    }

    private static async Task Close(WebSocket socket)
    {
        try
        {
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
                await socket.CloseAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None);
        }
        catch (WebSocketException)
        {
        }
    }
}

public sealed record CreateRoomRequest(string? Name, bool Public = true);
public sealed record RoomResponse(string Code, string? Name, int Players);
