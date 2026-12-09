using System.IO;
using System.Net.Http;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Channels;
using System.Text.Json;

namespace BossMod;

// One writer per socket; all game/config access stays on the framework thread in StaticSyncService.
public sealed class StaticSyncClient : IDisposable
{
    public const string Endpoint = "https://bossmod-rewired-static.dimaggio-colby.workers.dev";
    private readonly CancellationTokenSource _stop = new();
    private readonly Channel<string> _outgoing = Channel.CreateBounded<string>(new BoundedChannelOptions(32) { FullMode = BoundedChannelFullMode.DropOldest });
    private readonly ConcurrentQueue<StaticEnvelope> _incoming = new();
    private readonly Task _runner;
    private volatile bool _connected;
    private volatile string _status = "Connecting";
    public bool Connected => _connected;
    public string Status => _status;
    public bool TryRead(out StaticEnvelope? envelope) => _incoming.TryDequeue(out envelope);

    public StaticSyncClient(string room, string key, Uri? endpoint = null)
    {
        var uri = new UriBuilder(endpoint ?? new Uri(Endpoint)) { Scheme = endpoint?.Scheme == "http" ? "ws" : "wss", Path = "/rooms/" + room }.Uri;
        _runner = Run(uri, key, _stop.Token);
    }
    public void Send<T>(T message)
    {
        if (_connected) _outgoing.Writer.TryWrite(JsonSerializer.Serialize(message, StaticSyncProtocol.Json));
    }
    private async Task Run(Uri uri, string key, CancellationToken stop)
    {
        var failures = 0;
        while (!stop.IsCancellationRequested)
        {
            using var socket = new ClientWebSocket();
            using var attempt = CancellationTokenSource.CreateLinkedTokenSource(stop);
            socket.Options.SetRequestHeader("Authorization", "Bearer " + key);
            socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(15);
            socket.Options.KeepAliveTimeout = TimeSpan.FromSeconds(15);
            try
            {
                using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(stop))
                {
                    timeout.CancelAfter(TimeSpan.FromSeconds(15));
                    await socket.ConnectAsync(uri, timeout.Token).ConfigureAwait(false);
                }
                while (_outgoing.Reader.TryRead(out _)) { } // stale publishes/presence must not replay after reconnect
                _connected = true; _status = "Connected";
                var reader = Receive(socket, attempt.Token);
                var writer = SendLoop(socket, attempt.Token);
                await Task.WhenAny(reader, writer).ConfigureAwait(false);
                attempt.Cancel(); socket.Abort();
                try { await Task.WhenAll(reader, writer).ConfigureAwait(false); } catch (OperationCanceledException) { }
                failures = 0;
            }
            catch (Exception e) when (e is WebSocketException or HttpRequestException or OperationCanceledException or JsonException or IOException)
            { /* Never log credentials or downloaded content. */ }
            finally { _connected = false; attempt.Cancel(); socket.Abort(); }
            if (stop.IsCancellationRequested) break;
            _status = "Reconnecting — local guidance continues";
            try { await Task.Delay(TimeSpan.FromSeconds(Math.Min(30, Math.Pow(2, Math.Min(failures++, 5))) + Random.Shared.NextDouble()), stop).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
        }
        _status = "Disconnected";
    }
    private async Task Receive(ClientWebSocket socket, CancellationToken stop)
    {
        var buffer = new byte[8192];
        while (!stop.IsCancellationRequested)
        {
            using var data = new MemoryStream();
            WebSocketReceiveResult part;
            do
            {
                part = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), stop).ConfigureAwait(false);
                if (part.MessageType == WebSocketMessageType.Close) return;
                if (part.MessageType != WebSocketMessageType.Text || data.Length + part.Count > StaticSyncProtocol.MaxMessage) throw new IOException("Invalid static message");
                data.Write(buffer, 0, part.Count);
            } while (!part.EndOfMessage);
            if (_incoming.Count >= 64) throw new IOException("Static message backlog");
            if (JsonSerializer.Deserialize<StaticEnvelope>(data.ToArray(), StaticSyncProtocol.Json) is { } message) _incoming.Enqueue(message);
        }
    }
    private async Task SendLoop(ClientWebSocket socket, CancellationToken stop)
    {
        await foreach (var message in _outgoing.Reader.ReadAllAsync(stop).ConfigureAwait(false))
            await socket.SendAsync(new ArraySegment<byte>(Encoding.UTF8.GetBytes(message)), WebSocketMessageType.Text, true, stop).ConfigureAwait(false);
    }
    public void Dispose() { _stop.Cancel(); _outgoing.Writer.TryComplete(); } // do not block the game's framework thread
    public static async Task<bool> Create(string room, string owner, string member, CancellationToken stop = default)
    {
        using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        using var body = new StringContent(JsonSerializer.Serialize(new { owner, member }), Encoding.UTF8, "application/json");
        using var result = await http.PostAsync(Endpoint + "/rooms/" + room, body, stop).ConfigureAwait(false);
        return result.IsSuccessStatusCode;
    }
}
