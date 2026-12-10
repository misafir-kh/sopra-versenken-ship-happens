using System;
using System.IO;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace SopraVersenken.Network;

/// <summary>
/// Concrete WebSocket implementation of <see cref="IServerCommunication"/> backed by <see cref="ClientWebSocket"/>.
/// Supports both <c>ws://</c> (local Docker server) and <c>wss://</c> (online server) endpoints.
/// </summary>
public sealed class WebSocketClient : IServerCommunication
{
    private readonly TimeSpan _timeout;
    private ClientWebSocket? _socket;

    /// <summary>
    /// Initializes a new <see cref="WebSocketClient"/> with an optional per-operation timeout.
    /// </summary>
    /// <param name="timeout">Maximum duration allowed for connect, send, or receive operations (defaults to 5 seconds).</param>
    public WebSocketClient(TimeSpan? timeout = null)
    {
        _timeout = timeout ?? TimeSpan.FromSeconds(5);
    }

    /// <inheritdoc />
    public bool IsConnected => _socket is { State: WebSocketState.Open };

    /// <inheritdoc />
    public async Task ConnectAsync(Uri serverUri, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(serverUri);

        if (serverUri.Scheme is not ("ws" or "wss"))
        {
            throw new ArgumentException(
                $"Unsupported WebSocket URI scheme '{serverUri.Scheme}'. Expected 'ws' or 'wss'.",
                nameof(serverUri));
        }

        if (_socket != null)
        {
            await DisconnectAsync(cancellationToken).ConfigureAwait(false);
        }

        ClientWebSocket socket = new();
        using CancellationTokenSource timeoutCts = CreateLinkedTimeoutCts(cancellationToken);

        try
        {
            await socket.ConnectAsync(serverUri, timeoutCts.Token).ConfigureAwait(false);
            _socket = socket;
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public async Task SendRequestAsync(string messageJson, CancellationToken cancellationToken = default)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(messageJson);

        if (_socket is not { State: WebSocketState.Open })
        {
            throw new InvalidOperationException("Cannot send a message while the WebSocket connection is not open.");
        }

        byte[] payload = Encoding.UTF8.GetBytes(messageJson);
        using CancellationTokenSource timeoutCts = CreateLinkedTimeoutCts(cancellationToken);

        await _socket.SendAsync(
            new ArraySegment<byte>(payload),
            WebSocketMessageType.Text,
            endOfMessage: true,
            timeoutCts.Token).ConfigureAwait(false);
    }

    /// <inheritdoc />
    public async Task<string> ReceiveResponseAsync(CancellationToken cancellationToken = default)
    {
        if (_socket is not { State: WebSocketState.Open or WebSocketState.CloseReceived })
        {
            throw new InvalidOperationException("Cannot receive a message while the WebSocket connection is not open.");
        }

        byte[] buffer = new byte[4096];
        using MemoryStream messageStream = new();
        using CancellationTokenSource timeoutCts = CreateLinkedTimeoutCts(cancellationToken);

        while (true)
        {
            WebSocketReceiveResult result = await _socket.ReceiveAsync(
                new ArraySegment<byte>(buffer),
                timeoutCts.Token).ConfigureAwait(false);

            if (result.MessageType == WebSocketMessageType.Close)
            {
                throw new WebSocketException("The server closed the WebSocket connection before sending a response.");
            }

            if (result.MessageType != WebSocketMessageType.Text)
            {
                throw new InvalidDataException($"Expected a UTF-8 text WebSocket frame, but received {result.MessageType}.");
            }

            if (result.Count > 0)
            {
                messageStream.Write(buffer, 0, result.Count);
            }

            if (result.EndOfMessage)
            {
                break;
            }
        }

        return Encoding.UTF8.GetString(messageStream.ToArray());
    }

    /// <inheritdoc />
    public async Task DisconnectAsync(CancellationToken cancellationToken = default)
    {
        if (_socket == null)
        {
            return;
        }

        ClientWebSocket socket = _socket;
        _socket = null;

        try
        {
            if (socket.State is WebSocketState.Open or WebSocketState.CloseReceived)
            {
                using CancellationTokenSource timeoutCts = CreateLinkedTimeoutCts(cancellationToken);
                await socket.CloseAsync(
                    WebSocketCloseStatus.NormalClosure,
                    "Lightning requests completed",
                    timeoutCts.Token).ConfigureAwait(false);
            }
        }
        catch
        {
            // Ignore close handshake errors during teardown
        }
        finally
        {
            socket.Dispose();
        }
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await DisconnectAsync().ConfigureAwait(false);
    }

    /// <inheritdoc />
    public void Dispose()
    {
        ClientWebSocket? socket = _socket;
        _socket = null;
        socket?.Dispose();
    }

    private CancellationTokenSource CreateLinkedTimeoutCts(CancellationToken externalToken)
    {
        CancellationTokenSource cts = CancellationTokenSource.CreateLinkedTokenSource(externalToken);
        cts.CancelAfter(_timeout);
        return cts;
    }
}
