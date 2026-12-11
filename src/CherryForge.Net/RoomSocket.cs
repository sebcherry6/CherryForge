using System.Net.WebSockets;
using System.Text.Json;
using System.Threading.Channels;

namespace CherryForge.Net;

// A room on a CherryForge room server, over one WebSocket. Every binary message starts with a seat number:
// going out it's who it's for (255 = everyone), coming in it's who it's from. The server's own news comes
// as JSON text: welcome, joined, left, closed, no-room, room-full.
//
// The socket works on background tasks; the game only touches the queues.
public sealed class RoomSocket : NetRoomBase
{
    private const byte Everyone = 255;

    private readonly ClientWebSocket _socket = new();
    private readonly Channel<byte[]> _outgoing = Channel.CreateUnbounded<byte[]>(new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _stop = new();
    private readonly TaskCompletionSource<bool> _welcomed = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private volatile bool _connected;
    private volatile string _me = "";

    private RoomSocket()
    {
    }

    public override bool Connected => _connected;
    public override string MyId => _me;
    public override string HostId => "0";

    // connects and waits for the server to say we're in (or why not)
    public static async Task<RoomSocket> ConnectAsync(Uri uri, CancellationToken token)
    {
        var room = new RoomSocket();
        room._socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(10);
        await room._socket.ConnectAsync(uri, token).ConfigureAwait(false);
        room._connected = true;
        _ = Task.Run(room.ReceiveLoop);
        _ = Task.Run(room.SendLoop);

        using var wait = CancellationTokenSource.CreateLinkedTokenSource(token);
        wait.CancelAfter(TimeSpan.FromSeconds(5));
        try
        {
            await room._welcomed.Task.WaitAsync(wait.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            room.Dispose();
            throw new RoomException("The room server didn't answer");
        }
        if (room.Error != null)
        {
            var reason = room.Error;
            room.Dispose();
            throw new RoomException(reason);
        }
        return room;
    }

    public override void Send(string to, byte[] message)
    {
        if (_connected && byte.TryParse(to, out var seat))
            _outgoing.Writer.TryWrite(Framed(seat, message));
    }

    public override void Broadcast(byte[] message)
    {
        if (_connected)
            _outgoing.Writer.TryWrite(Framed(Everyone, message));
    }

    private static byte[] Framed(byte seat, byte[] message)
    {
        var data = new byte[message.Length + 1];
        data[0] = seat;
        message.CopyTo(data, 1);
        return data;
    }

    private async Task ReceiveLoop()
    {
        var buffer = new byte[64 * 1024];
        try
        {
            while (!_stop.IsCancellationRequested && _socket.State == WebSocketState.Open)
            {
                int length = 0;
                ValueWebSocketReceiveResult result;
                do
                {
                    if (length >= buffer.Length)
                        Array.Resize(ref buffer, buffer.Length * 2);
                    result = await _socket.ReceiveAsync(buffer.AsMemory(length), _stop.Token).ConfigureAwait(false);
                    length += result.Count;
                }
                while (!result.EndOfMessage && result.MessageType != WebSocketMessageType.Close);

                if (result.MessageType == WebSocketMessageType.Close)
                    break;
                if (result.MessageType == WebSocketMessageType.Text)
                    OnServerMessage(buffer.AsSpan(0, length));
                else if (length > 1)
                    Deliver(buffer[0].ToString(), buffer.AsSpan(1, length - 1).ToArray());
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
            Error ??= "Lost the connection to the room server";
        }
        finally
        {
            _connected = false;
            LeftAll();
            _welcomed.TrySetResult(false);
        }
    }

    private void OnServerMessage(ReadOnlySpan<byte> json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json.ToArray());
            var root = doc.RootElement;
            var type = root.TryGetProperty("type", out var t) ? t.GetString() : null;
            switch (type)
            {
                case "welcome":
                    _me = root.GetProperty("seat").GetInt32().ToString();
                    foreach (var member in root.GetProperty("members").EnumerateArray())
                        Joined(member.GetProperty("seat").GetInt32().ToString(), member.GetProperty("name").GetString());
                    _welcomed.TrySetResult(true);
                    break;
                case "joined":
                    Joined(root.GetProperty("seat").GetInt32().ToString(), root.GetProperty("name").GetString());
                    break;
                case "left":
                    Left(root.GetProperty("seat").GetInt32().ToString());
                    break;
                case "closed":
                    Error = "The host closed the room";
                    break;
                case "no-room":
                    Error = "There's no room with that code";
                    _welcomed.TrySetResult(false);
                    break;
                case "room-full":
                    Error = "That room's full";
                    _welcomed.TrySetResult(false);
                    break;
            }
        }
        catch (Exception e) when (e is JsonException or KeyNotFoundException or InvalidOperationException)
        {
        }
    }

    private async Task SendLoop()
    {
        try
        {
            await foreach (var message in _outgoing.Reader.ReadAllAsync(_stop.Token).ConfigureAwait(false))
                await _socket.SendAsync(message, WebSocketMessageType.Binary, true, _stop.Token).ConfigureAwait(false);
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
            _connected = false;
        }
    }

    public override void Dispose()
    {
        _connected = false;
        _outgoing.Writer.TryComplete();
        try
        {
            if (_socket.State == WebSocketState.Open)
                _socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "bye", CancellationToken.None).Wait(500);
        }
        catch (Exception e) when (e is WebSocketException or AggregateException or ObjectDisposedException)
        {
        }
        _stop.Cancel();
        _socket.Dispose();
    }
}
