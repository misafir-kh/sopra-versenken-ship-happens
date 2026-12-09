using System;

namespace SopraVersenken.Model;

/// <summary>
/// Represents a single square tile within one half of the game board.
/// </summary>
public class Tile
{
    public BoardSide Side { get; }
    public int X { get; }
    public int Y { get; }
    public TileState State { get; private set; }
    public bool IsOccupied => State == TileState.Occupied || State == TileState.Hit;
    public bool IsAttacked => State == TileState.Miss || State == TileState.Hit;

    /// <summary>
    /// Initializes a new empty tile at the specified coordinates.
    /// </summary>
    /// <param name="side">The board half this tile belongs to.</param>
    /// <param name="x">The zero-based horizontal column index.</param>
    /// <param name="y">The zero-based vertical row index.</param>
    public Tile(BoardSide side, int x, int y)
    {
        Side = side;
        X = x;
        Y = y;
        State = TileState.Empty;
    }

    /// <summary>
    /// Marks this empty tile as occupied by a ship during placement.
    /// </summary>
    public void SetOccupied()
    {
        // Prevent overlapping ship placements or modifying already attacked tiles
        if (State != TileState.Empty)
        {
            throw new InvalidOperationException($"Cannot occupy tile ({X}, {Y}) in state {State}.");
        }

        State = TileState.Occupied;
    }

    /// <summary>
    /// Resets an occupied tile back to empty when a ship is moved during placement.
    /// </summary>
    public void ClearOccupied()
    {
        if (State == TileState.Occupied)
        {
            State = TileState.Empty;
        }
    }

    /// <summary>
    /// Processes an attack on this tile and updates its state to hit or miss.
    /// </summary>
    /// <returns>True if a ship occupies this tile; otherwise false.</returns>
    public bool ReceiveAttack()
    {
        if (State == TileState.Occupied)
        {
            State = TileState.Hit;
            return true;
        }

        if (State == TileState.Empty)
        {
            State = TileState.Miss;
            return false;
        }

        // Preserve existing hit/miss state if struck again by area effects such as lightning
        return State == TileState.Hit;
    }

    /// <summary>
    /// Restores a previously saved tile state when loading a match.
    /// </summary>
    /// <param name="state">The tile state to restore.</param>
    public void RestoreState(TileState state)
    {
        State = state;
    }
}
