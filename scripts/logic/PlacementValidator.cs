using System;
using System.Collections.Generic;
using System.Linq;
using SopraVersenken.Model;

namespace SopraVersenken.Logic;

/// <summary>
/// Validates and executes ship placements on a board half according to the game rules.
/// </summary>
public static class PlacementValidator
{
    /// <summary>
    /// Checks whether a ship can be legally placed on the given board half at the specified anchor and orientation.
    /// </summary>
    /// <param name="half">The target board half for the placement.</param>
    /// <param name="ship">The ship to validate, including its size, shape, and current tiles.</param>
    /// <param name="startX">The zero-based top-left column index.</param>
    /// <param name="startY">The zero-based top-left row index.</param>
    /// <param name="orientation">The orientation to evaluate.</param>
    /// <returns>True if all required tiles lie within bounds and do not overlap other ships; otherwise false.</returns>
    public static bool IsValidPlacement(BoardHalf half, Ship ship, int startX, int startY, Orientation orientation)
    {
        ArgumentNullException.ThrowIfNull(half);
        ArgumentNullException.ThrowIfNull(ship);

        foreach ((int x, int y) in ship.GetOccupiedCoordinates(startX, startY, orientation))
        {
            // Reject immediately if any part of the ship extends beyond the board half
            if (!half.IsWithinBounds(x, y))
            {
                return false;
            }

            Tile tile = half.GetTile(x, y);

            // Reject overlaps with other ships, while allowing a placed ship to move or rotate across its own tiles
            if (tile.IsOccupied && !ship.OccupiedTiles.Contains(tile))
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Checks whether a ship can be legally placed using its current orientation.
    /// </summary>
    /// <param name="half">The target board half for the placement.</param>
    /// <param name="ship">The ship to validate.</param>
    /// <param name="startX">The zero-based top-left column index.</param>
    /// <param name="startY">The zero-based top-left row index.</param>
    /// <returns>True if the placement is valid; otherwise false.</returns>
    public static bool IsValidPlacement(BoardHalf half, Ship ship, int startX, int startY)
    {
        ArgumentNullException.ThrowIfNull(ship);
        return IsValidPlacement(half, ship, startX, startY, ship.Orientation);
    }

    /// <summary>
    /// Checks whether a ship can be legally placed on the specified side of the full game board.
    /// </summary>
    /// <param name="board">The complete game board.</param>
    /// <param name="side">The board side to place the ship on.</param>
    /// <param name="ship">The ship to validate.</param>
    /// <param name="startX">The zero-based top-left column index.</param>
    /// <param name="startY">The zero-based top-left row index.</param>
    /// <param name="orientation">The orientation to evaluate.</param>
    /// <returns>True if the placement is valid; otherwise false.</returns>
    public static bool IsValidPlacement(Board board, BoardSide side, Ship ship, int startX, int startY, Orientation orientation)
    {
        ArgumentNullException.ThrowIfNull(board);
        return IsValidPlacement(board.GetHalf(side), ship, startX, startY, orientation);
    }

    /// <summary>
    /// Attempts to place or reposition a ship on the given board half if the target position is valid.
    /// Keeps any previous valid placement intact if validation fails.
    /// </summary>
    /// <param name="half">The target board half.</param>
    /// <param name="ship">The ship to place or move.</param>
    /// <param name="startX">The zero-based top-left column index.</param>
    /// <param name="startY">The zero-based top-left row index.</param>
    /// <param name="orientation">The desired orientation.</param>
    /// <returns>True if the ship was validly placed; otherwise false.</returns>
    public static bool TryPlaceShip(BoardHalf half, Ship ship, int startX, int startY, Orientation orientation)
    {
        if (!IsValidPlacement(half, ship, startX, startY, orientation))
        {
            return false;
        }

        List<Tile> targetTiles = new(ship.Type.TileCount);
        foreach ((int x, int y) in ship.GetOccupiedCoordinates(startX, startY, orientation))
        {
            targetTiles.Add(half.GetTile(x, y));
        }

        ship.PlaceOn(targetTiles, startX, startY, orientation);
        return true;
    }

    /// <summary>
    /// Determines whether at least one legal placement exists for the given ship on the board half.
    /// </summary>
    /// <param name="half">The board half to search.</param>
    /// <param name="ship">The ship to check.</param>
    /// <returns>True if at least one valid coordinate and orientation pair exists; otherwise false.</returns>
    public static bool HasValidPlacement(BoardHalf half, Ship ship)
    {
        ArgumentNullException.ThrowIfNull(half);
        ArgumentNullException.ThrowIfNull(ship);

        for (int x = 0; x < half.Width; x++)
        {
            for (int y = 0; y < half.Height; y++)
            {
                if (IsValidPlacement(half, ship, x, y, Orientation.Horizontal) ||
                    IsValidPlacement(half, ship, x, y, Orientation.Vertical))
                {
                    return true;
                }
            }
        }

        return false;
    }
}
