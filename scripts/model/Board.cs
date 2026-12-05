using System;
using SopraVersenken.Config;

namespace SopraVersenken.Model;

/// <summary>
/// Represents the complete rectangular game board (<c>x * 2y</c> tiles) split into two equal halves.
/// </summary>
public class Board
{
    public int HalfWidth { get; }
    public int HalfHeight { get; }
    public int TotalWidth => HalfWidth;
    public int TotalHeight => HalfHeight * 2;
    public int TotalTiles => TotalWidth * TotalHeight;
    public BoardHalf PlayerHalf { get; }
    public BoardHalf OpponentHalf { get; }

    /// <summary>
    /// Initializes a new game board from a validated <see cref="GameConfig"/>.
    /// </summary>
    /// <param name="config">The game configuration defining half dimensions and fleet sizes.</param>
    public Board(GameConfig config)
        : this(ValidateAndGetWidth(config), config!.BoardHalfHeight)
    {
    }

    /// <summary>
    /// Initializes a new game board with explicit half dimensions.
    /// </summary>
    /// <param name="halfWidth">The width (<c>x</c>) of each board half in tiles.</param>
    /// <param name="halfHeight">The height (<c>y</c>) of each board half in tiles.</param>
    public Board(int halfWidth, int halfHeight)
    {
        PlayerHalf = new BoardHalf(BoardSide.Player, halfWidth, halfHeight);
        OpponentHalf = new BoardHalf(BoardSide.Opponent, halfWidth, halfHeight);
        HalfWidth = halfWidth;
        HalfHeight = halfHeight;
    }

    /// <summary>
    /// Returns the board half corresponding to the specified side.
    /// </summary>
    /// <param name="side">The board side to retrieve.</param>
    /// <returns>The matching <see cref="BoardHalf"/> instance.</returns>
    public BoardHalf GetHalf(BoardSide side)
    {
        return side == BoardSide.Player ? PlayerHalf : OpponentHalf;
    }

    /// <summary>
    /// Returns the tile at the specified half-local coordinates on the given board side.
    /// </summary>
    /// <param name="side">The board side containing the tile.</param>
    /// <param name="x">The zero-based column index.</param>
    /// <param name="y">The zero-based row index within the board half.</param>
    /// <returns>The requested <see cref="Tile"/>.</returns>
    public Tile GetTile(BoardSide side, int x, int y)
    {
        return GetHalf(side).GetTile(x, y);
    }

    /// <summary>
    /// Returns the tile at global board coordinates (<c>0..x-1</c>, <c>0..2y-1</c>),
    /// where the upper half (<c>y &lt; HalfHeight</c>) belongs to the opponent and the lower half to the player.
    /// </summary>
    /// <param name="globalX">The zero-based global column index.</param>
    /// <param name="globalY">The zero-based global row index across both halves.</param>
    /// <returns>The requested <see cref="Tile"/>.</returns>
    public Tile GetTile(int globalX, int globalY)
    {
        if (globalX < 0 || globalX >= TotalWidth || globalY < 0 || globalY >= TotalHeight)
        {
            throw new ArgumentOutOfRangeException($"Global coordinates ({globalX}, {globalY}) are outside the {TotalWidth}x{TotalHeight} board.");
        }

        // Map upper rows to the opponent's half and lower rows to the player's half
        return globalY < HalfHeight
            ? OpponentHalf.GetTile(globalX, globalY)
            : PlayerHalf.GetTile(globalX, globalY - HalfHeight);
    }

    private static int ValidateAndGetWidth(GameConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        // Ensure dimensions are positive and large enough to hold the configured fleet
        if (!ConfigManager.IsValidConfig(config))
        {
            throw new ArgumentException("Configuration is invalid or board dimensions are too small for the configured fleet.", nameof(config));
        }

        return config.BoardHalfWidth;
    }
}
