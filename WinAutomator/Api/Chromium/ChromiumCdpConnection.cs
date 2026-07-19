namespace WinAutomator.Api;

using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Text.Json;
using System.Text.Json.Serialization;

internal sealed class ChromiumCdpConnection : IDisposable
{
    private static readonly JsonSerializerOptions RequestJsonOptions = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    private readonly ClientWebSocket socket = new();
    private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonElement>> pending = new();
    private readonly SemaphoreSlim sendLock = new(1, 1);
    private readonly CancellationTokenSource lifetime = new();
    private Task? receiveTask;
    private int nextId;
    private bool disposed;

    public event Action<string, JsonElement, string?>? EventReceived;

    public bool IsConnected => this.socket.State == WebSocketState.Open;

    public static async Task<ChromiumCdpConnection> ConnectAsync(Uri endpoint, int timeoutMilliseconds)
    {
        ChromiumCdpConnection connection = new();
        using CancellationTokenSource timeout = new(Math.Max(1, timeoutMilliseconds));
        await connection.socket.ConnectAsync(endpoint, timeout.Token).ConfigureAwait(false);
        connection.receiveTask = connection.ReceiveLoopAsync();
        return connection;
    }

    public async Task<JsonElement> SendAsync(
        string method,
        object? parameters = null,
        int timeoutMilliseconds = 30000,
        string? sessionId = null)
    {
        ObjectDisposedException.ThrowIf(this.disposed, this);
        int id = Interlocked.Increment(ref this.nextId);
        TaskCompletionSource<JsonElement> completion = new(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!this.pending.TryAdd(id, completion))
        {
            throw new InvalidOperationException("Could not register CDP request " + id + ".");
        }

        try
        {
            byte[] payload = JsonSerializer.SerializeToUtf8Bytes(
                new CdpRequest(id, method, parameters, sessionId),
                RequestJsonOptions);
            await this.sendLock.WaitAsync(this.lifetime.Token).ConfigureAwait(false);
            try
            {
                await this.socket.SendAsync(payload, WebSocketMessageType.Text, true, this.lifetime.Token).ConfigureAwait(false);
            }
            finally
            {
                this.sendLock.Release();
            }

            using CancellationTokenSource timeout = new(Math.Max(1, timeoutMilliseconds));
            using CancellationTokenRegistration registration = timeout.Token.Register(() =>
                completion.TrySetException(new TimeoutException("CDP command timed out: " + method + ".")));
            return await completion.Task.ConfigureAwait(false);
        }
        finally
        {
            this.pending.TryRemove(id, out _);
        }
    }

    public void Dispose()
    {
        if (this.disposed)
        {
            return;
        }
        this.disposed = true;
        this.lifetime.Cancel();
        foreach (TaskCompletionSource<JsonElement> completion in this.pending.Values)
        {
            completion.TrySetException(new ObjectDisposedException(nameof(ChromiumCdpConnection)));
        }
        this.pending.Clear();
        this.socket.Dispose();
        this.sendLock.Dispose();
        this.lifetime.Dispose();
    }

    private async Task ReceiveLoopAsync()
    {
        byte[] buffer = new byte[64 * 1024];
        using MemoryStream message = new();
        try
        {
            while (!this.lifetime.IsCancellationRequested && this.socket.State == WebSocketState.Open)
            {
                WebSocketReceiveResult result = await this.socket.ReceiveAsync(buffer, this.lifetime.Token).ConfigureAwait(false);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    break;
                }

                message.Write(buffer, 0, result.Count);
                if (!result.EndOfMessage)
                {
                    continue;
                }

                ProcessMessage(message.ToArray());
                message.SetLength(0);
            }
        }
        catch (OperationCanceledException) when (this.lifetime.IsCancellationRequested)
        {
        }
        catch (Exception ex)
        {
            foreach (TaskCompletionSource<JsonElement> completion in this.pending.Values)
            {
                completion.TrySetException(ex);
            }
        }
    }

    private void ProcessMessage(byte[] utf8)
    {
        using JsonDocument document = JsonDocument.Parse(utf8);
        JsonElement root = document.RootElement;
        if (root.TryGetProperty("id", out JsonElement idElement)
            && this.pending.TryGetValue(idElement.GetInt32(), out TaskCompletionSource<JsonElement>? completion))
        {
            if (root.TryGetProperty("error", out JsonElement error))
            {
                string message = error.TryGetProperty("message", out JsonElement errorMessage)
                    ? errorMessage.GetString() ?? "CDP command failed."
                    : "CDP command failed.";
                completion.TrySetException(new InvalidOperationException(message));
            }
            else
            {
                completion.TrySetResult(root.TryGetProperty("result", out JsonElement result)
                    ? result.Clone()
                    : default);
            }
            return;
        }

        if (root.TryGetProperty("method", out JsonElement methodElement))
        {
            string method = methodElement.GetString() ?? "";
            JsonElement parameters = root.TryGetProperty("params", out JsonElement eventParameters)
                ? eventParameters.Clone()
                : default;
            string? sessionId = root.TryGetProperty("sessionId", out JsonElement session)
                ? session.GetString()
                : null;
            this.EventReceived?.Invoke(method, parameters, sessionId);
        }
    }

    private sealed record CdpRequest(int Id, string Method, object? Params, string? SessionId);
}
