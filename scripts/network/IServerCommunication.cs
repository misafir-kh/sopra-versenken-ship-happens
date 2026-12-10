using System;
using System.Threading;
using System.Threading.Tasks;

namespace SopraVersenken.Network;

/// <summary>
/// Abstracts low-level request/response transport to the external lightning server.
/// </summary>
public interface IServerCommunication : IAsyncDisposable, IDisposable
{
    /// <summary>
    /// Gets a value indicating whether an active connection to the server is open.
    /// </summary>
    bool IsConnected { get; }

    /// <summary>
    /// Opens a connection to the configured server URI.
    /// </summary>
    Task ConnectAsync(Uri serverUri, CancellationToken cancellationToken = default);

    /// <summary>
    /// Sends a single serialized JSON request message to the server.
    /// </summary>
    Task SendRequestAsync(string messageJson, CancellationToken cancellationToken = default);

    /// <summary>
    /// Receives a single complete JSON response message from the server.
    /// </summary>
    Task<string> ReceiveResponseAsync(CancellationToken cancellationToken = default);

    /// <summary>
    /// Cleanly closes and disposes the active connection.
    /// </summary>
    Task DisconnectAsync(CancellationToken cancellationToken = default);
}
