using System.Collections.Generic;

namespace SopraVersenken.Config;

/// <summary>
/// Stores all game settings loaded from the configuration file.
/// </summary>
public class GameConfig
{
    /// <summary>
    /// Gets or sets the WebSocket URL of the lightning event server (including ws:// or wss://).
    /// </summary>
    public string ServerUrl { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the width (x) of one board half.
    /// </summary>
    public int BoardHalfWidth { get; set; }

    /// <summary>
    /// Gets or sets the height (y) of one board half.
    /// </summary>
    public int BoardHalfHeight { get; set; }

    /// <summary>
    /// Gets or sets whether lightning events are enabled during the match.
    /// </summary>
    public bool LightningEnabled { get; set; }

    /// <summary>
    /// Gets or sets the round number in which lightning events start.
    /// </summary>
    public int LightningStartRound { get; set; }

    /// <summary>
    /// Gets or sets the configured ship types and quantities for each fleet.
    /// </summary>
    public List<ShipConfig> Ships { get; set; } = new();
}
