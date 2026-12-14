using System;
using System.Threading;
using System.Threading.Tasks;
using SopraVersenken.Config;
using SopraVersenken.Model;

namespace SopraVersenken.Network;

/// <summary>
/// Coordinates per-round WebSocket connections to request and parse lightning events
/// for both the player and the AI opponent, with fault-tolerant fallback on connection failures.
/// </summary>
public sealed class LightningService
{
    private readonly Func<IServerCommunication> _communicationFactory;

    /// <summary>
    /// Initializes a new <see cref="LightningService"/> using the specified or default <see cref="IServerCommunication"/> factory.
    /// </summary>
    /// <param name="communicationFactory">Optional factory for creating transport clients (injectable for unit tests).</param>
    public LightningService(Func<IServerCommunication>? communicationFactory = null)
    {
        _communicationFactory = communicationFactory ?? (() => new WebSocketClient());
    }

    /// <summary>
    /// Determines whether lightning events should be requested for the current state of <paramref name="game"/>.
    /// </summary>
    public bool ShouldRequestLightning(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return ShouldRequestLightning(game.Config, game.CurrentPhase, game.CurrentRound);
    }

    /// <summary>
    /// Determines whether lightning events are enabled and the configured start round has been reached.
    /// </summary>
    public static bool ShouldRequestLightning(GameConfig config, GamePhase phase, int currentRound)
    {
        ArgumentNullException.ThrowIfNull(config);
        return phase == GamePhase.Attack
               && config.LightningEnabled
               && currentRound >= config.LightningStartRound;
    }

    /// <summary>
    /// Connects to the configured WebSocket server at the start of an attack round, sends two separate
    /// <c>LIGHTNING_REQUEST</c> messages (one for the player and one for the AI regardless of starting party),
    /// parses both responses, and disconnects cleanly. If connecting fails, the round continues without lightning.
    /// </summary>
    public async Task<RoundLightningResult> RequestEventsAsync(
        Game game,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);

        if (!ShouldRequestLightning(game))
        {
            return RoundLightningResult.Skipped(game.CurrentRound);
        }

        if (!Uri.TryCreate(game.Config.ServerUrl, UriKind.Absolute, out Uri? serverUri) ||
            serverUri.Scheme is not ("ws" or "wss"))
        {
            return RoundLightningResult.FromConnectionFailure(
                game.CurrentRound,
                $"Invalid lightning server URL '{game.Config.ServerUrl}'.");
        }

        await using IServerCommunication client = _communicationFactory();

        try
        {
            await client.ConnectAsync(serverUri, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception ex)
        {
            await SafeDisconnectAsync(client).ConfigureAwait(false);
            return RoundLightningResult.FromConnectionFailure(game.CurrentRound, ex.Message);
        }

        try
        {
            LightningEvent playerEvent = await RequestForParticipantAsync(
                client,
                BoardSide.Player,
                game.CurrentRound,
                game.Config.BoardHalfWidth,
                game.Config.BoardHalfHeight,
                cancellationToken).ConfigureAwait(false);

            LightningEvent aiEvent = await RequestForParticipantAsync(
                client,
                BoardSide.Opponent,
                game.CurrentRound,
                game.Config.BoardHalfWidth,
                game.Config.BoardHalfHeight,
                cancellationToken).ConfigureAwait(false);

            return new RoundLightningResult(
                game.CurrentRound,
                wasAttempted: true,
                connectionFailed: false,
                playerEvent,
                aiEvent);
        }
        finally
        {
            await SafeDisconnectAsync(client).ConfigureAwait(false);
        }
    }

    private static async Task<LightningEvent> RequestForParticipantAsync(
        IServerCommunication client,
        BoardSide participant,
        int roundNumber,
        int boardWidth,
        int boardHeight,
        CancellationToken cancellationToken)
    {
        try
        {
            LightningRequest request = new(participant, boardWidth, boardHeight);
            string requestJson = request.CreateRequest();

            await client.SendRequestAsync(requestJson, cancellationToken).ConfigureAwait(false);
            string rawResponse = await client.ReceiveResponseAsync(cancellationToken).ConfigureAwait(false);

            LightningResponse parsed = LightningResponse.ParseResponse(rawResponse, boardWidth, boardHeight);
            return parsed.ToDomainEvent(participant, roundNumber);
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (FormatException ex)
        {
            return LightningEvent.RequestError(participant, roundNumber, ex.Message);
        }
        catch (Exception ex)
        {
            return LightningEvent.ConnectionFailed(participant, roundNumber, ex.Message);
        }
    }

    private static async Task SafeDisconnectAsync(IServerCommunication client)
    {
        try
        {
            await client.DisconnectAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch
        {
            // Ensure disconnect failures never interrupt match flow
        }
    }
}
