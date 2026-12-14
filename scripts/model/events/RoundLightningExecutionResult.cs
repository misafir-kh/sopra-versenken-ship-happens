using System;
using System.Collections.Generic;

namespace SopraVersenken.Model;

/// <summary>
/// Summarizes the complete round-start lightning evaluation, including server responses,
/// executed multi-tile strike outcomes, and immediate victory status.
/// </summary>
public sealed class RoundLightningExecutionResult
{
    /// <summary>
    /// Gets the 1-based attack round for which lightning events were processed.
    /// </summary>
    public int RoundNumber { get; }

    /// <summary>
    /// Gets the raw server query results for both participants.
    /// </summary>
    public RoundLightningResult ServerResult { get; }

    /// <summary>
    /// Gets the evaluated multi-tile strike outcome on the player's board half, if a strike occurred.
    /// </summary>
    public MultiAttackOutcome? PlayerStrikeOutcome { get; }

    /// <summary>
    /// Gets the evaluated multi-tile strike outcome on the AI opponent's board half, if a strike occurred.
    /// </summary>
    public MultiAttackOutcome? AiStrikeOutcome { get; }

    /// <summary>
    /// Gets a value indicating whether at least one lightning strike was executed.
    /// </summary>
    public bool HasAnyStrike => PlayerStrikeOutcome != null || AiStrikeOutcome != null;

    /// <summary>
    /// Gets a value indicating whether a fleet was completely sunk by the lightning strikes.
    /// </summary>
    public bool IsMatchFinished { get; }

    /// <summary>
    /// Gets the winning participant side if <see cref="IsMatchFinished"/> is <c>true</c>.
    /// </summary>
    public BoardSide? Winner { get; }

    /// <summary>
    /// Initializes a new <see cref="RoundLightningExecutionResult"/> instance.
    /// </summary>
    public RoundLightningExecutionResult(
        int roundNumber,
        RoundLightningResult serverResult,
        MultiAttackOutcome? playerStrikeOutcome,
        MultiAttackOutcome? aiStrikeOutcome,
        bool isMatchFinished,
        BoardSide? winner)
    {
        ArgumentNullException.ThrowIfNull(serverResult);

        RoundNumber = roundNumber;
        ServerResult = serverResult;
        PlayerStrikeOutcome = playerStrikeOutcome;
        AiStrikeOutcome = aiStrikeOutcome;
        IsMatchFinished = isMatchFinished;
        Winner = winner;
    }

    /// <summary>
    /// Creates a skipped result when lightning events were inactive or not applicable.
    /// </summary>
    public static RoundLightningExecutionResult Skipped(int roundNumber) =>
        new(
            roundNumber,
            RoundLightningResult.Skipped(roundNumber),
            playerStrikeOutcome: null,
            aiStrikeOutcome: null,
            isMatchFinished: false,
            winner: null);

    /// <summary>
    /// Builds a concise status message describing both parties' lightning outcomes for UI display.
    /// </summary>
    public string? BuildStatusMessage()
    {
        if (!ServerResult.WasAttempted)
        {
            return null;
        }

        if (ServerResult.ConnectionFailed)
        {
            return $"Round {RoundNumber}: Lightning server unreachable (skipped)";
        }

        List<string> parts = new(2)
        {
            $"Player: {ServerResult.PlayerEvent.StatusMessage}",
            $"AI: {ServerResult.AiEvent.StatusMessage}"
        };

        return $"Round {RoundNumber} Lightning — {string.Join(" | ", parts)}";
    }
}
