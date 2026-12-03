using System;
using SopraVersenken.Model;

namespace SopraVersenken.Logic;

/// <summary>
/// Validates and executes attacks against the opposing participant's board half.
/// </summary>
public class AttackManager
{
    /// <summary>
    /// Gets the active game board managed during combat.
    /// </summary>
    public Board Board { get; }

    /// <summary>
    /// Initializes a new attack manager bound to the given game board.
    /// </summary>
    /// <param name="board">The complete game board containing both participant halves.</param>
    public AttackManager(Board board)
    {
        ArgumentNullException.ThrowIfNull(board);
        Board = board;
    }

    /// <summary>
    /// Returns the opposing board half that the specified attacker targets.
    /// </summary>
    /// <param name="attackerSide">The side performing the attack.</param>
    /// <returns>The target <see cref="BoardHalf"/> belonging to the defender.</returns>
    public BoardHalf GetTargetHalf(BoardSide attackerSide)
    {
        return attackerSide == BoardSide.Player
            ? Board.OpponentHalf
            : Board.PlayerHalf;
    }

    /// <summary>
    /// Checks whether a regular attack by <paramref name="attackerSide"/> on (<paramref name="x"/>, <paramref name="y"/>) is legal.
    /// </summary>
    /// <param name="attackerSide">The side performing the attack.</param>
    /// <param name="x">The zero-based column index on the defender's board half.</param>
    /// <param name="y">The zero-based row index on the defender's board half.</param>
    /// <returns><c>true</c> if the coordinates lie within the opposing half and have not been attacked yet; otherwise <c>false</c>.</returns>
    public bool CanAttack(BoardSide attackerSide, int x, int y)
    {
        BoardHalf targetHalf = GetTargetHalf(attackerSide);
        if (!targetHalf.IsWithinBounds(x, y))
        {
            return false;
        }

        Tile targetTile = targetHalf.GetTile(x, y);
        return !targetTile.IsAttacked;
    }

    /// <summary>
    /// Checks whether a regular attack by <paramref name="attackerSide"/> on <paramref name="targetTile"/> is legal.
    /// </summary>
    /// <param name="attackerSide">The side performing the attack.</param>
    /// <param name="targetTile">The candidate tile to attack.</param>
    /// <returns><c>true</c> if the tile belongs to the opposing half and has not been attacked yet; otherwise <c>false</c>.</returns>
    public bool CanAttack(BoardSide attackerSide, Tile targetTile)
    {
        ArgumentNullException.ThrowIfNull(targetTile);

        BoardHalf targetHalf = GetTargetHalf(attackerSide);
        return targetTile.Side == targetHalf.Side && !targetTile.IsAttacked;
    }

    /// <summary>
    /// Executes a regular attack on the defender's tile at (<paramref name="x"/>, <paramref name="y"/>).
    /// </summary>
    /// <param name="attackerSide">The side performing the attack.</param>
    /// <param name="x">The zero-based column index on the defender's board half.</param>
    /// <param name="y">The zero-based row index on the defender's board half.</param>
    /// <returns>The executed <see cref="RegularAttack"/> instance containing hit/miss information.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when (<paramref name="x"/>, <paramref name="y"/>) is outside the defender's board half.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the target tile has already been attacked.</exception>
    public RegularAttack ExecuteAttack(BoardSide attackerSide, int x, int y)
    {
        BoardHalf targetHalf = GetTargetHalf(attackerSide);
        if (!targetHalf.IsWithinBounds(x, y))
        {
            throw new ArgumentOutOfRangeException(
                nameof(x),
                $"Target coordinates ({x}, {y}) lie outside the defending board half.");
        }

        Tile targetTile = targetHalf.GetTile(x, y);
        RegularAttack attack = new(targetTile);
        attack.Execute();
        return attack;
    }

    /// <summary>
    /// Attempts to execute a regular attack if the target coordinates are valid and unattacked.
    /// </summary>
    /// <param name="attackerSide">The side performing the attack.</param>
    /// <param name="x">The zero-based column index on the defender's board half.</param>
    /// <param name="y">The zero-based row index on the defender's board half.</param>
    /// <param name="attack">When this method returns <c>true</c>, contains the executed <see cref="RegularAttack"/>; otherwise <c>null</c>.</param>
    /// <returns><c>true</c> if the attack was valid and executed; otherwise <c>false</c>.</returns>
    public bool TryExecuteAttack(BoardSide attackerSide, int x, int y, out RegularAttack? attack)
    {
        if (!CanAttack(attackerSide, x, y))
        {
            attack = null;
            return false;
        }

        attack = ExecuteAttack(attackerSide, x, y);
        return true;
    }
}
