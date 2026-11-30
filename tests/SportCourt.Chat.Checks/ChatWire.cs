using System.Collections.Concurrent;
using System.Net;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;

internal sealed class ChatWire : IAsyncDisposable
{
    private readonly ClientWebSocket socket = new();
    private readonly CancellationTokenSource stop = new();
    private readonly SemaphoreSlim sendLock = new(1);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<JsonElement>> calls = new();
    private readonly Channel<JsonElement> events = Channel.CreateUnbounded<JsonElement>();
    private readonly TaskCompletionSource handshake = new(TaskCreationOptions.RunContinuationsAsynchronously);
    private Task? receiveTask;
    private int nextId;

    public static async Task<ChatWire> ConnectAsync(HttpClient http, CookieContainer cookies, Uri baseUri)
    {
        var negotiation = await http.PostAsync("/hubs/support-chat/negotiate?negotiateVersion=1", null);
        negotiation.EnsureSuccessStatusCode();
        using var payload = JsonDocument.Parse(await negotiation.Content.ReadAsStringAsync());
        var token = payload.RootElement.GetProperty("connectionToken").GetString();
        var uri = new UriBuilder(baseUri) { Scheme = "ws", Path = "/hubs/support-chat", Query = "id=" + Uri.EscapeDataString(token!) };
        var client = new ChatWire();
        client.socket.Options.Cookies = cookies;
        await client.socket.ConnectAsync(uri.Uri, CancellationToken.None);
        client.receiveTask = client.ReceiveAsync();
        await client.SendAsync(new { protocol = "json", version = 1 });
        await client.handshake.Task.WaitAsync(TimeSpan.FromSeconds(10));
        return client;
    }

    private async Task SendAsync(object value)
    {
        var bytes = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(value) + "\u001e");
        await sendLock.WaitAsync();
        try { await socket.SendAsync(bytes, WebSocketMessageType.Text, true, stop.Token); }
        finally { sendLock.Release(); }
    }

    public async Task<JsonElement> InvokeAsync(string method, params object[] arguments)
    {
        var id = Interlocked.Increment(ref nextId).ToString();
        var completion = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        calls[id] = completion;
        try
        {
            await SendAsync(new { type = 1, invocationId = id, target = method, arguments });
            return await completion.Task.WaitAsync(TimeSpan.FromSeconds(15));
        }
        finally { calls.TryRemove(id, out _); }
    }

    public async Task<JsonElement?> EventAsync(string target, TimeSpan? timeout = null)
    {
        using var deadline = new CancellationTokenSource(timeout ?? TimeSpan.FromSeconds(5));
        try
        {
            while (await events.Reader.WaitToReadAsync(deadline.Token))
                while (events.Reader.TryRead(out var message))
                    if (message.GetProperty("target").GetString() == target) return message;
        }
        catch (OperationCanceledException) { }
        return null;
    }

    private async Task ReceiveAsync()
    {
        var buffer = new byte[8192];
        var text = new StringBuilder();
        try
        {
            while (!stop.IsCancellationRequested)
            {
                using var bytes = new MemoryStream();
                WebSocketReceiveResult packet;
                do
                {
                    packet = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), stop.Token);
                    if (packet.MessageType == WebSocketMessageType.Close) return;
                    bytes.Write(buffer, 0, packet.Count);
                } while (!packet.EndOfMessage);
                text.Append(Encoding.UTF8.GetString(bytes.ToArray()));
                string raw;
                while ((raw = text.ToString()).IndexOf('\u001e') is var end && end >= 0)
                {
                    var frame = raw[..end];
                    text.Remove(0, end + 1);
                    if (frame.Length == 0) continue;
                    using var document = JsonDocument.Parse(frame);
                    var message = document.RootElement;
                    if (!message.TryGetProperty("type", out var type))
                    {
                        if (message.TryGetProperty("error", out var error)) handshake.TrySetException(new Exception(error.GetString()));
                        else handshake.TrySetResult();
                    }
                    else if (type.GetInt32() == 3)
                    {
                        var id = message.GetProperty("invocationId").GetString()!;
                        if (!calls.TryGetValue(id, out var call)) continue;
                        if (message.TryGetProperty("error", out var error)) call.TrySetException(new InvalidOperationException(error.GetString()));
                        else call.TrySetResult(message.TryGetProperty("result", out var result) ? result.Clone() : default);
                    }
                    else if (type.GetInt32() == 1) events.Writer.TryWrite(message.Clone());
                }
            }
        }
        catch (Exception error)
        {
            handshake.TrySetException(error);
            foreach (var call in calls.Values) call.TrySetException(error);
        }
    }

    public async ValueTask DisposeAsync()
    {
        stop.Cancel(); socket.Abort();
        if (receiveTask is not null) await receiveTask;
        socket.Dispose(); stop.Dispose(); sendLock.Dispose();
    }
}
