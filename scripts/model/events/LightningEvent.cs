using System;

namespace SopraVersenken.Model;

/// <summary>
/// Domain representation of a processed server lightning response for one participant's board half.
/// </summary>
public sealed class LightningEvent
{
    /// <summary>
    /// Gets the participant whose board half is affected by this lightning check.
    /// </summary>
    public BoardSide TargetSide { get; }

    /// <summary>
    /// Gets the 1-based attack round in which this event occurred.
    /// </summary>
    public int RoundNumber { get; }

    /// <summary>
    /// Gets the evaluated status of the lightning request.
    /// </summary>
    public LightningStatus Status { get; }

    /// <summary>
    /// Gets the zero-based target column index when <see cref="Status"/> is <see cref="LightningStatus.LightningStruck"/>.
    /// </summary>
    public int? TargetX { get; }

    /// <summary>
    /// Gets the zero-based target row index when <see cref="Status"/> is <see cref="LightningStatus.LightningStruck"/>.
    /// </summary>
    public int? TargetY { get; }

    /// <summary>
    /// Gets the optional error description returned by the server or connection layer.
    /// </summary>
    public string? ErrorMessage { get; }

    /// <summary>
    /// Gets a value indicating whether an actual lightning strike was granted.
    /// </summary>
    public bool IsStrike => Status == LightningStatus.LightningStruck && TargetX.HasValue && TargetY.HasValue;

    /// <summary>
    /// Gets a human-readable status message suitable for UI display.
    /// </summary>
    public string StatusMessage => Status switch
    {
        LightningStatus.LightningStruck => $"Lightning struck ({TargetX}, {TargetY})",
        LightningStatus.NoLightning => "No lightning event",
        LightningStatus.RequestError => string.IsNullOrWhiteSpace(ErrorMessage)
            ? "Lightning request error"
            : $"Lightning request error: {ErrorMessage}",
        LightningStatus.ConnectionFailed => "Lightning server unreachable (skipped)",
        _ => "Lightning inactive"
    };

    /// <summary>
    /// Initializes a new <see cref="LightningEvent"/> instance.
    /// </summary>
    public LightningEvent(
        BoardSide targetSide,
        int roundNumber,
        LightningStatus status,
        int? targetX = null,
        int? targetY = null,
        string? errorMessage = null)
    {
        if (status == LightningStatus.LightningStruck && (!targetX.HasValue || !targetY.HasValue))
        {
            throw new ArgumentException("A LightningStruck event requires valid TargetX and TargetY coordinates.");
        }

        TargetSide = targetSide;
        RoundNumber = roundNumber;
        Status = status;
        TargetX = targetX;
        TargetY = targetY;
        ErrorMessage = errorMessage;
    }

    public static LightningEvent Skipped(BoardSide side, int roundNumber) =>
        new(side, roundNumber, LightningStatus.Skipped);

    public static LightningEvent ConnectionFailed(BoardSide side, int roundNumber, string? reason = null) =>
        new(side, roundNumber, LightningStatus.ConnectionFailed, errorMessage: reason);

    public static LightningEvent RequestError(BoardSide side, int roundNumber, string? errorMessage = null) =>
        new(side, roundNumber, LightningStatus.RequestError, errorMessage: errorMessage);

    public static LightningEvent NoLightning(BoardSide side, int roundNumber) =>
        new(side, roundNumber, LightningStatus.NoLightning);

    public static LightningEvent Struck(BoardSide side, int roundNumber, int targetX, int targetY) =>
        new(side, roundNumber, LightningStatus.LightningStruck, targetX, targetY);
}
