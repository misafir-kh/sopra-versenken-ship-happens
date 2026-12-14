using System;
using System.Collections.Generic;
using System.Linq;
using SopraVersenken.Config;
using SopraVersenken.Model;

namespace SopraVersenken.Logic;

/// <summary>
/// Represents what the AI knows about a single tile on the player's board half
/// based solely on permitted observations.
/// </summary>
public enum KnownTileState
{
    Unknown,
    Miss,
    Hit,
    Sunk
}

/// <summary>
/// Stores strictly permitted information for AI target selection:
/// configuration data, starting party, and outcomes of the AI's own previous attacks.
/// Contains no reference to hidden player ship positions.
/// </summary>
public class AIKnowledge
{
    private readonly KnownTileState[,] _tileStates;
    private readonly List<(int X, int Y)> _activeHits = new();
    private readonly List<ShipType> _remainingShipTypes = new();
    private readonly List<ShipType> _sunkShipTypes = new();

    public int BoardWidth { get; }
    public int BoardHeight { get; }
    public BoardSide? FirstParty { get; private set; }
    public IReadOnlyList<ShipType> FleetShipTypes { get; }
    public IReadOnlyList<ShipType> RemainingShipTypes => _remainingShipTypes;
    public IReadOnlyList<ShipType> SunkShipTypes => _sunkShipTypes;
    public IReadOnlyList<(int X, int Y)> ActiveHits => _activeHits;

    /// <summary>
    /// Initializes a new AI knowledge base from the game configuration and optional starting party.
    /// </summary>
    /// <param name="config">The active game configuration.</param>
    /// <param name="firstParty">The party that executes the first regular attack in the attack phase.</param>
    public AIKnowledge(GameConfig config, BoardSide? firstParty = null)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (config.BoardHalfWidth <= 0 || config.BoardHalfHeight <= 0)
        {
            throw new ArgumentException("Board dimensions must be positive.", nameof(config));
        }

        BoardWidth = config.BoardHalfWidth;
        BoardHeight = config.BoardHalfHeight;
        FirstParty = firstParty;
        _tileStates = new KnownTileState[BoardWidth, BoardHeight];

        List<ShipType> allTypes = new();
        if (config.Ships != null)
        {
            foreach (ShipConfig shipConfig in config.Ships)
            {
                ShipType shipType = ShipType.FromConfig(shipConfig);
                for (int i = 0; i < shipConfig.Amount; i++)
                {
                    allTypes.Add(shipType);
                }
            }
        }

        FleetShipTypes = allTypes.AsReadOnly();
        _remainingShipTypes.AddRange(allTypes);
    }

    /// <summary>
    /// Sets or updates the party that started the attack phase.
    /// </summary>
    public void SetFirstParty(BoardSide firstParty)
    {
        FirstParty = firstParty;
    }

    /// <summary>
    /// Checks whether (<paramref name="x"/>, <paramref name="y"/>) lies within the target board half.
    /// </summary>
    public bool IsWithinBounds(int x, int y)
    {
        return x >= 0 && x < BoardWidth && y >= 0 && y < BoardHeight;
    }

    /// <summary>
    /// Returns the AI's known state for the tile at (<paramref name="x"/>, <paramref name="y"/>).
    /// </summary>
    public KnownTileState GetTileState(int x, int y)
    {
        if (!IsWithinBounds(x, y))
        {
            throw new ArgumentOutOfRangeException(nameof(x), $"Coordinates ({x}, {y}) are out of bounds.");
        }

        return _tileStates[x, y];
    }

    /// <summary>
    /// Returns whether the tile at (<paramref name="x"/>, <paramref name="y"/>) has already been attacked.
    /// </summary>
    public bool IsAttacked(int x, int y)
    {
        return GetTileState(x, y) != KnownTileState.Unknown;
    }

    /// <summary>
    /// Returns <c>true</c> if at least one tile on the target half has not yet been attacked.
    /// </summary>
    public bool HasUnattackedTiles()
    {
        for (int x = 0; x < BoardWidth; x++)
        {
            for (int y = 0; y < BoardHeight; y++)
            {
                if (_tileStates[x, y] == KnownTileState.Unknown)
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Records the result of an evaluated <see cref="AttackOutcome"/> into the AI's knowledge base.
    /// </summary>
    public void RecordAttackOutcome(AttackOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(outcome);

        RecordAttack(
            outcome.TargetTile.X,
            outcome.TargetTile.Y,
            outcome.IsHit,
            outcome.IsShipSunk,
            outcome.HitShip?.Type);
    }

    /// <summary>
    /// Records an attack observation at (<paramref name="x"/>, <paramref name="y"/>).
    /// </summary>
    public void RecordAttack(int x, int y, bool isHit, bool isSunk = false, ShipType? sunkShipType = null)
    {
        if (!IsWithinBounds(x, y))
        {
            throw new ArgumentOutOfRangeException(nameof(x), $"Coordinates ({x}, {y}) are out of bounds.");
        }

        if (!isHit)
        {
            if (_tileStates[x, y] == KnownTileState.Unknown)
            {
                _tileStates[x, y] = KnownTileState.Miss;
            }
            return;
        }

        if (_tileStates[x, y] != KnownTileState.Sunk)
        {
            _tileStates[x, y] = KnownTileState.Hit;
            if (!_activeHits.Contains((x, y)))
            {
                _activeHits.Add((x, y));
            }
        }

        if (isSunk)
        {
            MarkShipSunkAt(x, y, sunkShipType);
        }
    }

    private void MarkShipSunkAt(int x, int y, ShipType? sunkShipType)
    {
        List<(int X, int Y)> cluster = CollectConnectedHits(x, y);

        if (sunkShipType != null && cluster.Count > sunkShipType.TileCount)
        {
            cluster = ResolveSunkShipTiles(cluster, x, y, sunkShipType);
        }

        foreach ((int cx, int cy) in cluster)
        {
            _tileStates[cx, cy] = KnownTileState.Sunk;
            _activeHits.Remove((cx, cy));
        }

        if (sunkShipType != null)
        {
            int idx = _remainingShipTypes.FindIndex(t =>
                t.Name.Equals(sunkShipType.Name, StringComparison.OrdinalIgnoreCase) &&
                t.TileCount == sunkShipType.TileCount);

            if (idx >= 0)
            {
                ShipType removed = _remainingShipTypes[idx];
                _remainingShipTypes.RemoveAt(idx);
                _sunkShipTypes.Add(removed);
            }
        }
        else if (cluster.Count > 0)
        {
            int idx = _remainingShipTypes.FindIndex(t => t.TileCount == cluster.Count);
            if (idx >= 0)
            {
                ShipType removed = _remainingShipTypes[idx];
                _remainingShipTypes.RemoveAt(idx);
                _sunkShipTypes.Add(removed);
            }
        }
    }

    private static List<(int X, int Y)> ResolveSunkShipTiles(
        List<(int X, int Y)> cluster,
        int lastX,
        int lastY,
        ShipType sunkShipType)
    {
        HashSet<(int X, int Y)> clusterSet = new(cluster);
        List<List<(int X, int Y)>> candidates = new();

        if (sunkShipType.IsQuadrant)
        {
            for (int dx = -1; dx <= 0; dx++)
            {
                for (int dy = -1; dy <= 0; dy++)
                {
                    int sx = lastX + dx;
                    int sy = lastY + dy;
                    List<(int X, int Y)> square = new(4)
                    {
                        (sx, sy),
                        (sx + 1, sy),
                        (sx, sy + 1),
                        (sx + 1, sy + 1)
                    };

                    if (square.All(clusterSet.Contains))
                    {
                        candidates.Add(square);
                    }
                }
            }
        }
        else
        {
            int len = sunkShipType.Length;
            if (len == 1)
            {
                candidates.Add(new List<(int X, int Y)> { (lastX, lastY) });
            }
            else
            {
                for (int startX = lastX - len + 1; startX <= lastX; startX++)
                {
                    List<(int X, int Y)> horizontal = new(len);
                    for (int i = 0; i < len; i++)
                    {
                        horizontal.Add((startX + i, lastY));
                    }

                    if (horizontal.All(clusterSet.Contains))
                    {
                        candidates.Add(horizontal);
                    }
                }

                for (int startY = lastY - len + 1; startY <= lastY; startY++)
                {
                    List<(int X, int Y)> vertical = new(len);
                    for (int i = 0; i < len; i++)
                    {
                        vertical.Add((lastX, startY + i));
                    }

                    if (vertical.All(clusterSet.Contains))
                    {
                        candidates.Add(vertical);
                    }
                }
            }
        }

        if (candidates.Count == 1)
        {
            return candidates[0];
        }

        if (candidates.Count > 1)
        {
            return candidates
                .OrderBy(cand => ScoreCandidateSplit(clusterSet, cand))
                .First();
        }

        return cluster
            .OrderBy(pos => Math.Abs(pos.X - lastX) + Math.Abs(pos.Y - lastY))
            .Take(sunkShipType.TileCount)
            .ToList();
    }

    private static (int Components, int BorderTouches) ScoreCandidateSplit(
        HashSet<(int X, int Y)> clusterSet,
        List<(int X, int Y)> candidate)
    {
        HashSet<(int X, int Y)> candidateSet = new(candidate);
        HashSet<(int X, int Y)> remaining = new(clusterSet);
        remaining.ExceptWith(candidateSet);

        int components = 0;
        HashSet<(int X, int Y)> visited = new();
        int[] dx = { -1, 1, 0, 0 };
        int[] dy = { 0, 0, -1, 1 };

        foreach ((int X, int Y) cell in remaining)
        {
            if (!visited.Add(cell))
            {
                continue;
            }

            components++;
            Queue<(int X, int Y)> queue = new();
            queue.Enqueue(cell);

            while (queue.Count > 0)
            {
                (int cx, int cy) = queue.Dequeue();
                for (int i = 0; i < 4; i++)
                {
                    (int X, int Y) next = (cx + dx[i], cy + dy[i]);
                    if (remaining.Contains(next) && visited.Add(next))
                    {
                        queue.Enqueue(next);
                    }
                }
            }
        }

        int borderTouches = 0;
        foreach ((int cx, int cy) in candidate)
        {
            for (int i = 0; i < 4; i++)
            {
                if (remaining.Contains((cx + dx[i], cy + dy[i])))
                {
                    borderTouches++;
                }
            }
        }

        return (components, borderTouches);
    }

    private List<(int X, int Y)> CollectConnectedHits(int startX, int startY)
    {
        List<(int X, int Y)> visited = new();
        Queue<(int X, int Y)> queue = new();

        if (_tileStates[startX, startY] == KnownTileState.Hit)
        {
            visited.Add((startX, startY));
            queue.Enqueue((startX, startY));
        }

        int[] dx = { -1, 1, 0, 0 };
        int[] dy = { 0, 0, -1, 1 };

        while (queue.Count > 0)
        {
            (int cx, int cy) = queue.Dequeue();
            for (int i = 0; i < 4; i++)
            {
                int nx = cx + dx[i];
                int ny = cy + dy[i];
                if (IsWithinBounds(nx, ny) &&
                    _tileStates[nx, ny] == KnownTileState.Hit &&
                    !visited.Contains((nx, ny)))
                {
                    visited.Add((nx, ny));
                    queue.Enqueue((nx, ny));
                }
            }
        }

        return visited;
    }

    /// <summary>
    /// Reconstructs permitted AI attack observations from the restored player board half and fleet
    /// without inspecting any unattacked ship positions.
    /// </summary>
    public void RestoreFromBoard(BoardHalf playerHalf, Fleet playerFleet)
    {
        ArgumentNullException.ThrowIfNull(playerHalf);
        ArgumentNullException.ThrowIfNull(playerFleet);

        if (playerHalf.Width != BoardWidth || playerHalf.Height != BoardHeight)
        {
            throw new ArgumentException("Player board half dimensions do not match AIKnowledge.", nameof(playerHalf));
        }

        foreach (Ship ship in playerFleet.Ships.Where(s => s.IsPlaced && s.IsSunk()))
        {
            IReadOnlyList<Tile> tiles = ship.OccupiedTiles;
            for (int i = 0; i < tiles.Count; i++)
            {
                Tile tile = tiles[i];
                bool isLastTile = i == tiles.Count - 1;
                RecordAttack(
                    tile.X,
                    tile.Y,
                    isHit: true,
                    isSunk: isLastTile,
                    sunkShipType: isLastTile ? ship.Type : null);
            }
        }

        for (int x = 0; x < BoardWidth; x++)
        {
            for (int y = 0; y < BoardHeight; y++)
            {
                if (_tileStates[x, y] != KnownTileState.Unknown)
                {
                    continue;
                }

                Tile tile = playerHalf.GetTile(x, y);
                if (tile.State == TileState.Miss)
                {
                    RecordAttack(x, y, isHit: false);
                }
                else if (tile.State == TileState.Hit)
                {
                    RecordAttack(x, y, isHit: true, isSunk: false);
                }
            }
        }
    }
}
