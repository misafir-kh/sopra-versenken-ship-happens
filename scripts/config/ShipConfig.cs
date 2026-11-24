namespace SopraVersenken.Config;

/// <summary>
/// Represents the configuration of a single ship type including its name, tile length, and fleet amount.
/// </summary>
public class ShipConfig
{
    /// <summary>
    /// Gets or sets the display name of the ship type.
    /// </summary>
    public string Name { get; set; } = string.Empty;

    /// <summary>
    /// Gets or sets the number of tiles occupied by this ship type.
    /// </summary>
    public int Length { get; set; }

    /// <summary>
    /// Gets or sets how many ships of this type belong to each fleet.
    /// </summary>
    public int Amount { get; set; }
}
