using System;

namespace SopraVersenken.Model;

/// <summary>
/// Represents one rectangular half of the game board assigned to either the player or the AI opponent.
/// </summary>
public class BoardHalf
{
    private readonly Tile[,] _tiles;

    public BoardSide Side { get; }
    public int Width { get; }
    public int Height { get; }
    public int TotalTiles => Width * Height;

    /// <summary>
    /// Initializes a new board half and populates its <c>x * y</c> tile grid.
    /// </summary>
    /// <param name="side">The owner side of this board half.</param>
    /// <param name="width">The horizontal width (<c>x</c>) in tiles.</param>
    /// <param name="height">The vertical height (<c>y</c>) in tiles.</param>
    public BoardHalf(BoardSide side, int width, int height)
    {
        // Reject non-positive dimensions to guarantee a valid grid
        if (width <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(width), "Board half width must be greater than zero.");
        }

        if (height <= 0)
        {
            throw new ArgumentOutOfRangeException(nameof(height), "Board half height must be greater than zero.");
        }

        Side = side;
        Width = width;
        Height = height;
        _tiles = new Tile[width, height];

        for (int x = 0; x < width; x++)
        {
            for (int y = 0; y < height; y++)
            {
                _tiles[x, y] = new Tile(side, x, y);
            }
        }
    }

    /// <summary>
    /// Checks whether the given zero-based coordinates lie inside this board half.
    /// </summary>
    /// <param name="x">The zero-based column index.</param>
    /// <param name="y">The zero-based row index.</param>
    /// <returns>True if the coordinates are within bounds; otherwise false.</returns>
    public bool IsWithinBounds(int x, int y)
    {
        return x >= 0 && x < Width && y >= 0 && y < Height;
    }

    /// <summary>
    /// Returns the tile at the specified zero-based coordinates within this board half.
    /// </summary>
    /// <param name="x">The zero-based column index.</param>
    /// <param name="y">The zero-based row index.</param>
    /// <returns>The <see cref="Tile"/> at (<paramref name="x"/>, <paramref name="y"/>).</returns>
    public Tile GetTile(int x, int y)
    {
        if (!IsWithinBounds(x, y))
        {
            throw new ArgumentOutOfRangeException($"Coordinates ({x}, {y}) are outside the {Width}x{Height} board half.");
        }

        return _tiles[x, y];
    }

    /// <summary>
    /// Attempts to retrieve the tile at the specified coordinates without throwing an exception.
    /// </summary>
    /// <param name="x">The zero-based column index.</param>
    /// <param name="y">The zero-based row index.</param>
    /// <param name="tile">The retrieved tile if within bounds; otherwise null.</param>
    /// <returns>True if the coordinates are within bounds; otherwise false.</returns>
    public bool TryGetTile(int x, int y, out Tile? tile)
    {
        if (!IsWithinBounds(x, y))
        {
            tile = null;
            return false;
        }

        tile = _tiles[x, y];
        return true;
    }
}
