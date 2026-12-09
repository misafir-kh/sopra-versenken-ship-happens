using System;
using SopraVersenken.Model;

namespace SopraVersenken.Logic;

/// <summary>
/// Validates and executes attacks against the opposing participant's board half
/// and evaluates hits, misses, and completely sunk ships.
/// </summary>
public class AttackManager
{
    /// <summary>
    /// Gets the active game board managed during combat.
    /// </summary>
    public Board Board { get; }

    /// <summary>
    /// Gets the player's fleet used to resolve hits and sunk ships on <see cref="Board.PlayerHalf"/>.
    /// </summary>
    public Fleet? PlayerFleet { get; }

    /// <summary>
    /// Gets the AI opponent's fleet used to resolve hits and sunk ships on <see cref="Board.OpponentHalf"/>.
    /// </summary>
    public Fleet? OpponentFleet { get; }

    /// <summary>
    /// Initializes a new attack manager bound only to the game board.
    /// </summary>
    /// <param name="board">The complete game board containing both participant halves.</param>
    public AttackManager(Board board)
    {
        ArgumentNullException.ThrowIfNull(board);
        Board = board;
    }

    /// <summary>
    /// Initializes a new attack manager bound to the game board and both participant fleets.
    /// </summary>
    /// <param name="board">The complete game board containing both participant halves.</param>
    /// <param name="playerFleet">The player's fleet placed on <see cref="Board.PlayerHalf"/>.</param>
    /// <param name="opponentFleet">The AI opponent's fleet placed on <see cref="Board.OpponentHalf"/>.</param>
    public AttackManager(Board board, Fleet playerFleet, Fleet opponentFleet)
        : this(board)
    {
        ArgumentNullException.ThrowIfNull(playerFleet);
        ArgumentNullException.ThrowIfNull(opponentFleet);

        PlayerFleet = playerFleet;
        OpponentFleet = opponentFleet;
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
    /// Returns the defending fleet targeted by <paramref name="attackerSide"/>, if configured.
    /// </summary>
    /// <param name="attackerSide">The side performing the attack.</param>
    /// <returns>The defending <see cref="Fleet"/>, or <c>null</c> if fleets were not supplied.</returns>
    public Fleet? GetTargetFleet(BoardSide attackerSide)
    {
        return attackerSide == BoardSide.Player
            ? OpponentFleet
            : PlayerFleet;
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
    /// Executes a regular attack on the defender's tile at (<paramref name="x"/>, <paramref name="y"/>)
    /// and evaluates whether it resulted in a miss, a hit, or a sunk ship.
    /// </summary>
    /// <param name="attackerSide">The side performing the attack.</param>
    /// <param name="x">The zero-based column index on the defender's board half.</param>
    /// <param name="y">The zero-based row index on the defender's board half.</param>
    /// <returns>The evaluated <see cref="AttackOutcome"/>.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when (<paramref name="x"/>, <paramref name="y"/>) is outside the defender's board half.</exception>
    /// <exception cref="InvalidOperationException">Thrown when the target tile has already been attacked.</exception>
    public AttackOutcome ExecuteAttack(BoardSide attackerSide, int x, int y)
    {
        BoardHalf targetHalf = GetTargetHalf(attackerSide);
        if (!targetHalf.IsWithinBounds(x, y))
        {
            throw new ArgumentOutOfRangeException(
                nameof(x),
                $"Target coordinates ({x}, {y}) lie outside the defending board half.");
        }

        Tile targetTile = targetHalf.GetTile(x, y);
        bool wasOccupiedBeforeAttack = targetTile.State == TileState.Occupied;

        RegularAttack attack = new(targetTile);
        attack.Execute();

        return EvaluateAttack(attackerSide, attack, wasOccupiedBeforeAttack);
    }

    /// <summary>
    /// Attempts to execute and evaluate a regular attack if the target coordinates are valid and unattacked.
    /// </summary>
    /// <param name="attackerSide">The side performing the attack.</param>
    /// <param name="x">The zero-based column index on the defender's board half.</param>
    /// <param name="y">The zero-based row index on the defender's board half.</param>
    /// <param name="outcome">When this method returns <c>true</c>, contains the evaluated <see cref="AttackOutcome"/>; otherwise <c>null</c>.</param>
    /// <returns><c>true</c> if the attack was valid and executed; otherwise <c>false</c>.</returns>
    public bool TryExecuteAttack(BoardSide attackerSide, int x, int y, out AttackOutcome? outcome)
    {
        if (!CanAttack(attackerSide, x, y))
        {
            outcome = null;
            return false;
        }

        outcome = ExecuteAttack(attackerSide, x, y);
        return true;
    }

    /// <summary>
    /// Evaluates an already executed <see cref="Attack"/> and updates the affected ship's hit state if necessary.
    /// </summary>
    /// <param name="attackerSide">The side that performed the attack.</param>
    /// <param name="attack">The executed attack to evaluate.</param>
    /// <param name="wasOccupiedBeforeAttack">
    /// Whether the tile was undamaged (<see cref="TileState.Occupied"/>) prior to the attack,
    /// preventing duplicate hit increments during multi-hit area effects.
    /// </param>
    /// <returns>The evaluated <see cref="AttackOutcome"/>.</returns>
    public AttackOutcome EvaluateAttack(BoardSide attackerSide, Attack attack, bool wasOccupiedBeforeAttack = true)
    {
        ArgumentNullException.ThrowIfNull(attack);

        if (!attack.IsExecuted)
        {
            throw new InvalidOperationException("Cannot evaluate an attack that has not been executed yet.");
        }

        Tile targetTile = attack.TargetTile;

        if (!attack.IsHit)
        {
            ProcessMiss(targetTile);
            return new AttackOutcome(attack, targetTile, isHit: false);
        }

        Fleet? defenderFleet = GetTargetFleet(attackerSide);
        Ship? hitShip = defenderFleet?.GetShipAt(targetTile);
        bool wasAlreadySunk = hitShip != null && CheckShipSunk(hitShip);

        ProcessHit(defenderFleet, targetTile, wasOccupiedBeforeAttack);

        bool isShipSunk = CheckShipSunk(hitShip);
        bool isNewlySunk = isShipSunk && !wasAlreadySunk;

        return new AttackOutcome(
            attack,
            targetTile,
            isHit: true,
            hitShip: hitShip,
            isShipSunk: isShipSunk,
            isNewlySunk: isNewlySunk);
    }

    /// <summary>
    /// Processes a hit on a ship tile by updating the occupying ship's hit count.
    /// </summary>
    /// <param name="defenderFleet">The defending fleet containing the struck ship.</param>
    /// <param name="targetTile">The struck tile.</param>
    /// <param name="wasOccupiedBeforeAttack">
    /// <c>true</c> if the tile had not been hit before; <c>false</c> if struck again by an area effect.
    /// </param>
    /// <returns>The struck <see cref="Ship"/>, or <c>null</c> if no fleet or ship was found.</returns>
    public Ship? ProcessHit(Fleet? defenderFleet, Tile targetTile, bool wasOccupiedBeforeAttack = true)
    {
        ArgumentNullException.ThrowIfNull(targetTile);

        Ship? ship = defenderFleet?.GetShipAt(targetTile);
        if (ship != null && wasOccupiedBeforeAttack)
        {
            ship.ReceiveHit();
        }

        return ship;
    }

    /// <summary>
    /// Processes a miss on an empty water tile.
    /// </summary>
    /// <param name="targetTile">The missed tile.</param>
    public void ProcessMiss(Tile targetTile)
    {
        ArgumentNullException.ThrowIfNull(targetTile);
        // Tile state is already marked as TileState.Miss by Tile.ReceiveAttack()
    }

    /// <summary>
    /// Checks whether all tiles occupied by <paramref name="ship"/> have been hit.
    /// </summary>
    /// <param name="ship">The ship to check.</param>
    /// <returns><c>true</c> if <paramref name="ship"/> is non-null and completely sunk; otherwise <c>false</c>.</returns>
    public bool CheckShipSunk(Ship? ship)
    {
        return ship != null && ship.IsSunk();
    }
}
