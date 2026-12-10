namespace SopraVersenken.Model;

/// <summary>
/// Represents the outcome state of a lightning event check for one participant in a round.
/// </summary>
public enum LightningStatus
{
    /// <summary>
    /// Lightning events were not requested (disabled in config or start round not yet reached).
    /// </summary>
    Skipped,

    /// <summary>
    /// Connecting to or communicating with the lightning WebSocket server failed.
    /// </summary>
    ConnectionFailed,

    /// <summary>
    /// The server rejected the request with <c>REQUEST_ERROR</c> or returned an invalid payload.
    /// </summary>
    RequestError,

    /// <summary>
    /// The server responded with <c>NO_LIGHTNING</c>.
    /// </summary>
    NoLightning,

    /// <summary>
    /// The server responded with <c>LIGHTNING_STRUCK</c> including valid target coordinates.
    /// </summary>
    LightningStruck
}
