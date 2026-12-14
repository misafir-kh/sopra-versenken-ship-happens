using System;
using System.Collections.Generic;
using SopraVersenken.Model;

namespace SopraVersenken.Logic;

/// <summary>
/// Validates and executes regular and multi-tile special attacks against board halves
/// and evaluates hits, misses, completely sunk ships, and defeat status.
/// </summary>
public class AttackManager
{
    private static readonly (int Dx, int Dy)[] OrthogonalOffsets =
    {
        (0, -1),
        (1, 0),
        (0, 1),
        (-1, 0)
    };

    private static readonly (int Dx, int Dy)[] DiagonalOffsets =
    {
        (-1, -1),
        (1, -1),
        (1, 1),
        (-1, 1)
    };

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
    /// Gets the victory checker associated with this attack manager.
    /// </summary>
    public VictoryChecker VictoryChecker { get; }

    /// <summary>
    /// Initializes a new attack manager bound only to the game board.
    /// </summary>
    /// <param name="board">The complete game board containing both participant halves.</param>
    public AttackManager(Board board)
    {
        ArgumentNullException.ThrowIfNull(board);
        Board = board;
        VictoryChecker = new VictoryChecker();
    }

    /// <summary>
    /// Initializes a new attack manager bound to the game board and both participant fleets.
    /// </summary>
    /// <param name="board">The complete game board containing both participant halves.</param>
    /// <param name="playerFleet">The player's fleet placed on <see cref="Board.PlayerHalf"/>.</param>
    /// <param name="opponentFleet">The AI opponent's fleet placed on <see cref="Board.OpponentHalf"/>.</param>
    /// <param name="victoryChecker">Optional victory checker instance.</param>
    public AttackManager(
        Board board,
        Fleet playerFleet,
        Fleet opponentFleet,
        VictoryChecker? victoryChecker = null)
        : this(board)
    {
        ArgumentNullException.ThrowIfNull(playerFleet);
        ArgumentNullException.ThrowIfNull(opponentFleet);

        PlayerFleet = playerFleet;
        OpponentFleet = opponentFleet;
        VictoryChecker = victoryChecker ?? new VictoryChecker();
    }

    /// <summary>
    /// Returns the board half belonging to <paramref name="side"/>.
    /// </summary>
    public BoardHalf GetHalf(BoardSide side)
    {
        return side == BoardSide.Player
            ? Board.PlayerHalf
            : Board.OpponentHalf;
    }

    /// <summary>
    /// Returns the fleet belonging to <paramref name="side"/>, if configured.
    /// </summary>
    public Fleet? GetFleet(BoardSide side)
    {
        return side == BoardSide.Player
            ? PlayerFleet
            : OpponentFleet;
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
    /// Returns the center tile at (<paramref name="centerX"/>, <paramref name="centerY"/>) on <paramref name="targetSide"/>
    /// followed by its up to four valid orthogonal neighbor tiles within board half bounds.
    /// </summary>
    /// <param name="targetSide">The board half containing the target coordinates.</param>
    /// <param name="centerX">The zero-based column index of the strike center.</param>
    /// <param name="centerY">The zero-based row index of the strike center.</param>
    /// <returns>An ordered list starting with the center tile followed by valid orthogonal neighbors.</returns>
    /// <exception cref="ArgumentOutOfRangeException">Thrown when the center coordinate is outside <paramref name="targetSide"/>.</exception>
    public IReadOnlyList<Tile> GetOrthogonalAreaTiles(BoardSide targetSide, int centerX, int centerY)
    {
        BoardHalf half = GetHalf(targetSide);
        if (!half.IsWithinBounds(centerX, centerY))
        {
            throw new ArgumentOutOfRangeException(
                nameof(centerX),
                $"Lightning center ({centerX}, {centerY}) lies outside the {targetSide} board half.");
        }

        List<Tile> tiles = new(5)
        {
            half.GetTile(centerX, centerY)
        };

        foreach ((int dx, int dy) in OrthogonalOffsets)
        {
            int nx = centerX + dx;
            int ny = centerY + dy;
            if (half.TryGetTile(nx, ny, out Tile? neighbor) && neighbor != null)
            {
                tiles.Add(neighbor);
            }
        }

        return tiles.AsReadOnly();
    }

    /// <summary>
    /// Returns all valid, distinct diagonal corner tiles adjacent to the given ship tiles on <paramref name="targetSide"/>
    /// (excluding the ship tiles themselves and out-of-bounds coordinates).
    /// </summary>
    /// <param name="targetSide">The board half containing the tiles.</param>
    /// <param name="originCoordinates">The coordinates of the ship triggering the diagonal area effect.</param>
    /// <returns>Distinct in-bounds diagonal corner tiles.</returns>
    public IReadOnlyList<Tile> GetDiagonalCornerTiles(
        BoardSide targetSide,
        IEnumerable<(int X, int Y)> originCoordinates)
    {
        ArgumentNullException.ThrowIfNull(originCoordinates);

        BoardHalf half = GetHalf(targetSide);
        HashSet<(int X, int Y)> originSet = new(originCoordinates);
        HashSet<(int X, int Y)> seenTargets = new();
        List<Tile> cornerTiles = new();

        foreach ((int ox, int oy) in originSet)
        {
            foreach ((int dx, int dy) in DiagonalOffsets)
            {
                int tx = ox + dx;
                int ty = oy + dy;
                if (originSet.Contains((tx, ty)) || !seenTargets.Add((tx, ty)))
                {
                    continue;
                }

                if (half.TryGetTile(tx, ty, out Tile? tile) && tile != null)
                {
                    cornerTiles.Add(tile);
                }
            }
        }

        return cornerTiles.AsReadOnly();
    }

    /// <summary>
    /// Executes an automated lightning strike described by a granted <see cref="LightningEvent"/>.
    /// </summary>
    /// <param name="lightningEvent">The lightning event with status <see cref="LightningStatus.LightningStruck"/>.</param>
    /// <returns>A <see cref="MultiAttackOutcome"/> summarizing all affected tiles and sunk ships.</returns>
    /// <exception cref="ArgumentNullException">Thrown when <paramref name="lightningEvent"/> is <c>null</c>.</exception>
    /// <exception cref="InvalidOperationException">Thrown when <paramref name="lightningEvent"/> does not represent a strike.</exception>
    public MultiAttackOutcome ExecuteLightningStrike(LightningEvent lightningEvent)
    {
        ArgumentNullException.ThrowIfNull(lightningEvent);

        if (!lightningEvent.IsStrike)
        {
            throw new InvalidOperationException(
                $"Cannot execute lightning strike for event status {lightningEvent.Status}.");
        }

        return ExecuteLightningStrike(
            lightningEvent.TargetSide,
            lightningEvent.TargetX!.Value,
            lightningEvent.TargetY!.Value);
    }

    /// <summary>
    /// Executes an automated lightning strike on <paramref name="targetSide"/> at (<paramref name="targetX"/>, <paramref name="targetY"/>)
    /// and its valid orthogonal neighbor tiles, including already-attacked tiles without duplicate hit increments.
    /// </summary>
    /// <param name="targetSide">The board half struck by the lightning event.</param>
    /// <param name="targetX">The zero-based column index of the lightning target tile.</param>
    /// <param name="targetY">The zero-based row index of the lightning target tile.</param>
    /// <returns>A <see cref="MultiAttackOutcome"/> summarizing all affected tiles and sunk ships.</returns>
    public MultiAttackOutcome ExecuteLightningStrike(BoardSide targetSide, int targetX, int targetY)
    {
        IReadOnlyList<Tile> affectedTiles = GetOrthogonalAreaTiles(targetSide, targetX, targetY);
        BoardSide evaluatingAttackerSide = GetOpposingSide(targetSide);

        List<AttackOutcome> outcomes = new(affectedTiles.Count);
        int newlyDamagedTileCount = 0;

        for (int i = 0; i < affectedTiles.Count; i++)
        {
            Tile tile = affectedTiles[i];
            bool wasOccupiedBeforeAttack = tile.State == TileState.Occupied;
            if (wasOccupiedBeforeAttack)
            {
                newlyDamagedTileCount++;
            }

            LightningAttack lightningAttack = new(tile, isCenterTile: i == 0);
            lightningAttack.Execute();

            AttackOutcome outcome = EvaluateAttack(
                evaluatingAttackerSide,
                lightningAttack,
                wasOccupiedBeforeAttack);
            outcomes.Add(outcome);
        }

        bool isTargetFleetDefeated = GetFleet(targetSide)?.IsDefeated() ?? false;
        return new MultiAttackOutcome(
            targetSide,
            outcomes,
            newlyDamagedTileCount,
            isTargetFleetDefeated);
    }

    /// <summary>
    /// Executes a multi-tile special-ability attack across all valid, distinct target coordinates on <paramref name="targetSide"/>.
    /// Out-of-bounds coordinates are ignored, and already-attacked tiles are processed safely without duplicate hit increments.
    /// </summary>
    /// <param name="targetSide">The board half struck by the special ability.</param>
    /// <param name="targetCoordinates">The candidate coordinates affected by the special ability.</param>
    /// <returns>A <see cref="MultiAttackOutcome"/> summarizing all affected tiles and sunk ships.</returns>
    public MultiAttackOutcome ExecuteSpecialAbilityAttack(
        BoardSide targetSide,
        IEnumerable<(int X, int Y)> targetCoordinates)
    {
        ArgumentNullException.ThrowIfNull(targetCoordinates);

        BoardHalf half = GetHalf(targetSide);
        BoardSide evaluatingAttackerSide = GetOpposingSide(targetSide);
        HashSet<(int X, int Y)> visited = new();
        List<AttackOutcome> outcomes = new();
        int newlyDamagedTileCount = 0;

        foreach ((int x, int y) in targetCoordinates)
        {
            if (!visited.Add((x, y)) || !half.TryGetTile(x, y, out Tile? tile) || tile == null)
            {
                continue;
            }

            bool wasOccupiedBeforeAttack = tile.State == TileState.Occupied;
            if (wasOccupiedBeforeAttack)
            {
                newlyDamagedTileCount++;
            }

            AbilityAreaAttack abilityAttack = new(tile);
            abilityAttack.Execute();

            AttackOutcome outcome = EvaluateAttack(
                evaluatingAttackerSide,
                abilityAttack,
                wasOccupiedBeforeAttack);
            outcomes.Add(outcome);
        }

        bool isTargetFleetDefeated = GetFleet(targetSide)?.IsDefeated() ?? false;
        return new MultiAttackOutcome(
            targetSide,
            outcomes,
            newlyDamagedTileCount,
            isTargetFleetDefeated);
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

    /// <summary>
    /// Determines the up to four diagonal corner coordinates outside a <paramref name="ship"/>
    /// on its own board half and maps them onto the defender's board half.
    /// Out-of-bounds coordinates on the defending half are ignored.
    /// </summary>
    public IReadOnlyList<(int X, int Y)> GetQuadrantSpecialAbilityCoordinates(
        BoardSide attackerSide,
        Ship sunkShip)
    {
        ArgumentNullException.ThrowIfNull(sunkShip);

        if (!sunkShip.IsPlaced || !sunkShip.Type.IsQuadrant)
        {
            return Array.Empty<(int X, int Y)>();
        }

        BoardHalf defenderHalf = GetTargetHalf(attackerSide);
        int x = sunkShip.StartX;
        int y = sunkShip.StartY;

        // Only the 4 outer diagonal corner coordinates of the 2x2 ship block
        (int X, int Y)[] outerCorners =
        {
            (x - 1, y - 1),
            (x + 2, y - 1),
            (x + 2, y + 2),
            (x - 1, y + 2)
        };

        List<(int X, int Y)> mappedTargets = new(4);
        foreach ((int cx, int cy) in outerCorners)
        {
            if (defenderHalf.IsWithinBounds(cx, cy))
            {
                mappedTargets.Add((cx, cy));
            }
        }

        return mappedTargets.AsReadOnly();
    }

    /// <summary>
    /// Executes the quadrant ship's sinking special ability against the opposing board half
    /// when <paramref name="sunkShip"/> is a newly sunk quadrant ship.
    /// </summary>
    public MultiAttackOutcome? ExecuteQuadrantSunkSpecialAbility(
        BoardSide attackerSide,
        Ship? sunkShip,
        bool isNewlySunk)
    {
        if (!isNewlySunk || sunkShip == null || !sunkShip.Type.IsQuadrant)
        {
            return null;
        }

        IReadOnlyList<(int X, int Y)> targets = GetQuadrantSpecialAbilityCoordinates(attackerSide, sunkShip);
        if (targets.Count == 0)
        {
            return null;
        }

        BoardSide targetSide = GetOpposingSide(attackerSide);
        return ExecuteSpecialAbilityAttack(targetSide, targets);
    }

    private static BoardSide GetOpposingSide(BoardSide side)
    {
        return side == BoardSide.Player ? BoardSide.Opponent : BoardSide.Player;
    }
}
