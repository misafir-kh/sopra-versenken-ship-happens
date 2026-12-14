using System;
using SopraVersenken.Config;

namespace SopraVersenken.Model;

/// <summary>
/// Defines the blueprint of a ship category including its name, dimensions, and tile count.
/// </summary>
public class ShipType
{
    public string Name { get; }
    public int Length { get; }
    public bool IsQuadrant { get; }
    public int TileCount => IsQuadrant ? 4 : Length;

    /// <summary>
    /// Initializes a new ship type definition.
    /// </summary>
    /// <param name="name">The display name of the ship type.</param>
    /// <param name="length">The linear length in tiles (must be at least 1).</param>
    /// <param name="isQuadrant">True if this ship uses a 2x2 square shape instead of a linear strip.</param>
    public ShipType(string name, int length, bool isQuadrant = false)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            throw new ArgumentException("Ship type name must not be empty.", nameof(name));
        }

        if (length <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(length), "Ship length must be greater than zero.");
        }

        Name = name;
        Length = isQuadrant ? 2 : length;
        IsQuadrant = isQuadrant;
    }

    /// <summary>
    /// Creates a <see cref="ShipType"/> from a parsed <see cref="ShipConfig"/> entry.
    /// </summary>
    /// <param name="config">The ship configuration entry from <c>config.json</c>.</param>
    /// <returns>A matching <see cref="ShipType"/> instance.</returns>
    public static ShipType FromConfig(ShipConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        // Automatically detect the optional 2x2 Quadrant ship by name
        bool isQuadrant = config.Name.Contains("Quadrant", StringComparison.OrdinalIgnoreCase);
        return new ShipType(config.Name, config.Length, isQuadrant);
    }
}
