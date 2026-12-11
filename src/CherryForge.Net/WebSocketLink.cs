using System.Collections.Concurrent;
using System.Net.WebSockets;
using System.Text.Json;
using System.Threading.Channels;

namespace CherryForge.Net;

// A link through the room server: the server just passes every binary message on to the other player in
// the room. It also sends a few text messages of its own (JSON with a "type"): peer-joined, peer-left,
// no-room and room-full.
//
// The socket works on background tasks; the game only ever touches the queues, once a tick.
public sealed class WebSocketLink : INetLink, IDisposable
{
    private readonly ClientWebSocket _socket = new();
    private readonly ConcurrentQueue<byte[]> _incoming = new();
    private readonly Channel<byte[]> _outgoing = Channel.CreateUnbounded<byte[]>(new UnboundedChannelOptions { SingleReader = true });
    private readonly CancellationTokenSource _stop = new();
    private volatile bool _connected;
    private volatile bool _peerPresent;
    private volatile string? _peerName;
    private volatile string? _error;

    public bool Connected => _connected;
    public bool PeerPresent => _peerPresent;
    public string? PeerName => _peerName;

    // why it closed, if the server said
    public string? Error => _error;

    private WebSocketLink()
    {
    }

    public static async Task<WebSocketLink> ConnectAsync(Uri uri, CancellationToken token)
    {
        var link = new WebSocketLink();
        link._socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(10);
        await link._socket.ConnectAsync(uri, token).ConfigureAwait(false);
        link._connected = true;
        _ = Task.Run(link.ReceiveLoop);
        _ = Task.Run(link.SendLoop);
        return link;
    }

    public void Send(byte[] message)
    {
        if (_connected)
            _outgoing.Writer.TryWrite(message);
    }

    public bool TryReceive(out byte[] message) => _incoming.TryDequeue(out message!);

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
                else
                    _incoming.Enqueue(buffer.AsSpan(0, length).ToArray());
            }
        }
        catch (Exception e) when (e is WebSocketException or OperationCanceledException or ObjectDisposedException)
        {
            _error ??= "Lost the connection to the server";
        }
        finally
        {
            _connected = false;
            _peerPresent = false;
        }
    }

    private void OnServerMessage(ReadOnlySpan<byte> json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json.ToArray());
            var type = doc.RootElement.TryGetProperty("type", out var t) ? t.GetString() : null;
            switch (type)
            {
                case "peer-joined":
                    _peerName = doc.RootElement.TryGetProperty("name", out var n) ? n.GetString() : null;
                    _peerPresent = true;
                    break;
                case "peer-left":
                    _peerPresent = false;
                    break;
                case "no-room":
                    _error = "There's no room with that code";
                    break;
                case "room-full":
                    _error = "That room's already got two fighters in it";
                    break;
            }
        }
        catch (JsonException)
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

    public void Dispose()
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
        _stop.Dispose();
    }
}
