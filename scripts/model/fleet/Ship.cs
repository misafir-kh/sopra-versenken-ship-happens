using System;
using System.Collections.Generic;

namespace SopraVersenken.Model;

/// <summary>
/// Represents an individual ship instance belonging to a player's or AI's fleet.
/// </summary>
public class Ship
{
    private readonly List<Tile> _occupiedTiles = new();

    public ShipType Type { get; }
    public Orientation Orientation { get; private set; }
    public int HitCount { get; private set; }
    public int StartX { get; private set; }
    public int StartY { get; private set; }
    public bool IsPlaced => _occupiedTiles.Count > 0;
    public IReadOnlyList<Tile> OccupiedTiles => _occupiedTiles;

    /// <summary>
    /// Initializes a new unplaced ship of the given type.
    /// </summary>
    /// <param name="type">The ship type defining size and shape.</param>
    /// <param name="orientation">The initial orientation of the ship.</param>
    public Ship(ShipType type, Orientation orientation = Orientation.Horizontal)
    {
        ArgumentNullException.ThrowIfNull(type);

        Type = type;
        Orientation = orientation;
        HitCount = 0;
    }

    /// <summary>
    /// Rotates the ship by 90 degrees between horizontal and vertical orientation.
    /// </summary>
    public void Rotate()
    {
        Orientation = Orientation == Orientation.Horizontal
            ? Orientation.Vertical
            : Orientation.Horizontal;
    }

    /// <summary>
    /// Calculates all board-half coordinates this ship would occupy from the given top-left anchor.
    /// </summary>
    /// <param name="startX">The zero-based anchor column index.</param>
    /// <param name="startY">The zero-based anchor row index.</param>
    /// <param name="orientation">The orientation to evaluate.</param>
    /// <returns>A list of (<c>X</c>, <c>Y</c>) coordinates covered by the ship.</returns>
    public List<(int X, int Y)> GetOccupiedCoordinates(int startX, int startY, Orientation orientation)
    {
        List<(int X, int Y)> coordinates = new(Type.TileCount);

        // 2x2 quadrant ships always occupy a 2x2 block regardless of rotation
        if (Type.IsQuadrant)
        {
            coordinates.Add((startX, startY));
            coordinates.Add((startX + 1, startY));
            coordinates.Add((startX, startY + 1));
            coordinates.Add((startX + 1, startY + 1));
            return coordinates;
        }

        for (int i = 0; i < Type.Length; i++)
        {
            int x = orientation == Orientation.Horizontal ? startX + i : startX;
            int y = orientation == Orientation.Vertical ? startY + i : startY;
            coordinates.Add((x, y));
        }

        return coordinates;
    }

    /// <summary>
    /// Assigns the ship to the specified board tiles and marks those tiles as occupied.
    /// </summary>
    /// <param name="tiles">The validated tiles covered by this ship.</param>
    /// <param name="startX">The zero-based anchor column index.</param>
    /// <param name="startY">The zero-based anchor row index.</param>
    /// <param name="orientation">The final placement orientation.</param>
    public void PlaceOn(IEnumerable<Tile> tiles, int startX, int startY, Orientation orientation)
    {
        ArgumentNullException.ThrowIfNull(tiles);

        ClearPlacement();

        foreach (Tile tile in tiles)
        {
            tile.SetOccupied();
            _occupiedTiles.Add(tile);
        }

        if (_occupiedTiles.Count != Type.TileCount)
        {
            ClearPlacement();
            throw new ArgumentException($"Expected {Type.TileCount} tiles for {Type.Name}, but received {_occupiedTiles.Count}.", nameof(tiles));
        }

        StartX = startX;
        StartY = startY;
        Orientation = orientation;
    }

    /// <summary>
    /// Removes the ship from its currently occupied tiles when repositioning during the placement phase.
    /// </summary>
    public void ClearPlacement()
    {
        foreach (Tile tile in _occupiedTiles)
        {
            tile.ClearOccupied();
        }

        _occupiedTiles.Clear();
    }

    /// <summary>
    /// Records a hit on this ship.
    /// </summary>
    public void ReceiveHit()
    {
        if (HitCount < Type.TileCount)
        {
            HitCount++;
        }
    }

    /// <summary>
    /// Checks whether all tiles of this ship have been hit.
    /// </summary>
    /// <returns>True if the ship is completely sunk; otherwise false.</returns>
    public bool IsSunk()
    {
        return HitCount >= Type.TileCount;
    }

/// <summary>
    /// Restores the ship's saved hit count when loading a match snapshot.
    /// </summary>
    /// <param name="hitCount">The saved number of hits (<c>0..Type.TileCount</c>).</param>
    public void RestoreHitCount(int hitCount)
    {
        if (hitCount < 0 || hitCount > Type.TileCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(hitCount),
                hitCount,
                $"Hit count for {Type.Name} must be between 0 and {Type.TileCount}.");
        }

        HitCount = hitCount;
    }
}
