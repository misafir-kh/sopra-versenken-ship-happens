using System;

namespace SopraVersenken.Model;

/// <summary>
/// Encapsulates the lightning server results for both participants at the start of an attack round.
/// </summary>
public sealed class RoundLightningResult
{
    /// <summary>
    /// Gets the 1-based round number for which lightning events were evaluated.
    /// </summary>
    public int RoundNumber { get; }

    /// <summary>
    /// Gets a value indicating whether lightning events were active and attempted in this round.
    /// </summary>
    public bool WasAttempted { get; }

    /// <summary>
    /// Gets a value indicating whether the WebSocket connection failed so the round continues without lightning.
    /// </summary>
    public bool ConnectionFailed { get; }

    /// <summary>
    /// Gets the lightning result for the human player's board half.
    /// </summary>
    public LightningEvent PlayerEvent { get; }

    /// <summary>
    /// Gets the lightning result for the AI opponent's board half.
    /// </summary>
    public LightningEvent AiEvent { get; }

    /// <summary>
    /// Gets a value indicating whether at least one party received a lightning strike.
    /// </summary>
    public bool HasAnyStrike => PlayerEvent.IsStrike || AiEvent.IsStrike;

    /// <summary>
    /// Initializes a new <see cref="RoundLightningResult"/> instance.
    /// </summary>
    public RoundLightningResult(
        int roundNumber,
        bool wasAttempted,
        bool connectionFailed,
        LightningEvent playerEvent,
        LightningEvent aiEvent)
    {
        ArgumentNullException.ThrowIfNull(playerEvent);
        ArgumentNullException.ThrowIfNull(aiEvent);

        RoundNumber = roundNumber;
        WasAttempted = wasAttempted;
        ConnectionFailed = connectionFailed;
        PlayerEvent = playerEvent;
        AiEvent = aiEvent;
    }

    /// <summary>
    /// Returns the <see cref="LightningEvent"/> corresponding to <paramref name="side"/>.
    /// </summary>
    public LightningEvent GetEventFor(BoardSide side) =>
        side == BoardSide.Player ? PlayerEvent : AiEvent;

    public static RoundLightningResult Skipped(int roundNumber) =>
        new(
            roundNumber,
            wasAttempted: false,
            connectionFailed: false,
            LightningEvent.Skipped(BoardSide.Player, roundNumber),
            LightningEvent.Skipped(BoardSide.Opponent, roundNumber));

    public static RoundLightningResult FromConnectionFailure(int roundNumber, string? reason = null) =>
        new(
            roundNumber,
            wasAttempted: true,
            connectionFailed: true,
            LightningEvent.ConnectionFailed(BoardSide.Player, roundNumber, reason),
            LightningEvent.ConnectionFailed(BoardSide.Opponent, roundNumber, reason));
}
