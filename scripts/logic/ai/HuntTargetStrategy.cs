using System;
using System.Collections.Generic;
using System.Linq;
using SopraVersenken.Model;

namespace SopraVersenken.Logic;

/// <summary>
/// Intelligent Hunt-and-Target attack strategy backed by a ship-placement probability density map.
/// Switches to focused neighbor/line/quadrant pursuit after hits and uses parity-weighted
/// probability density during hunt mode, completing well under 1 ms.
/// </summary>
public class HuntTargetStrategy : IAttackStrategy
{
    private readonly Random _random;

    /// <summary>
    /// Initializes a new Hunt-and-Target strategy with an optional random generator for tie-breaking.
    /// </summary>
    public HuntTargetStrategy(Random? random = null)
    {
        _random = random ?? Random.Shared;
    }

    /// <inheritdoc />
    public (int X, int Y) CalculateNextTarget(AIKnowledge knowledge)
    {
        ArgumentNullException.ThrowIfNull(knowledge);

        if (!knowledge.HasUnattackedTiles())
        {
            throw new InvalidOperationException("No unattacked tiles remain on the target board half.");
        }

        int[,] heatmap = BuildProbabilityHeatmap(knowledge);

        if (knowledge.ActiveHits.Count > 0)
        {
            (int X, int Y)? targetModePick = SelectTargetInTargetMode(knowledge, heatmap);
            if (targetModePick.HasValue)
            {
                return targetModePick.Value;
            }
        }

        return SelectTargetInHuntMode(knowledge, heatmap);
    }

    private (int X, int Y)? SelectTargetInTargetMode(AIKnowledge knowledge, int[,] heatmap)
    {
        Dictionary<(int X, int Y), int> candidateScores = new();

        void AddScore(int x, int y, int bonus)
        {
            if (!knowledge.IsWithinBounds(x, y) || knowledge.IsAttacked(x, y))
            {
                return;
            }

            int baseScore = Math.Max(1, heatmap[x, y]);
            candidateScores.TryGetValue((x, y), out int current);
            candidateScores[(x, y)] = current + baseScore + bonus;
        }

        // 1. Prioritize completing 2x2 Quadrant ships if any remaining ship is a quadrant
        if (knowledge.RemainingShipTypes.Any(t => t.IsQuadrant))
        {
            for (int x = 0; x < knowledge.BoardWidth - 1; x++)
            {
                for (int y = 0; y < knowledge.BoardHeight - 1; y++)
                {
                    (int X, int Y)[] block = { (x, y), (x + 1, y), (x, y + 1), (x + 1, y + 1) };
                    if (block.Any(c => knowledge.GetTileState(c.X, c.Y) is KnownTileState.Miss or KnownTileState.Sunk))
                    {
                        continue;
                    }

                    int hitCount = block.Count(c => knowledge.GetTileState(c.X, c.Y) == KnownTileState.Hit);
                    if (hitCount >= 2)
                    {
                        foreach ((int bx, int by) in block)
                        {
                            if (!knowledge.IsAttacked(bx, by))
                            {
                                AddScore(bx, by, hitCount * 40);
                            }
                        }
                    }
                }
            }
        }

        // 2. Extend collinear hit streaks along their axis
        HashSet<(int X, int Y)> hitSet = new(knowledge.ActiveHits);
        foreach ((int hx, int hy) in knowledge.ActiveHits)
        {
            if (hitSet.Contains((hx + 1, hy)) && !hitSet.Contains((hx - 1, hy)))
            {
                int endX = hx;
                while (hitSet.Contains((endX + 1, hy)))
                {
                    endX++;
                }

                AddScore(hx - 1, hy, 50);
                AddScore(endX + 1, hy, 50);
            }

            if (hitSet.Contains((hx, hy + 1)) && !hitSet.Contains((hx, hy - 1)))
            {
                int endY = hy;
                while (hitSet.Contains((hx, endY + 1)))
                {
                    endY++;
                }

                AddScore(hx, hy - 1, 50);
                AddScore(hx, endY + 1, 50);
            }
        }

        // 3. Always include unattacked orthogonal neighbors of all active hits
        int[] dx = { -1, 1, 0, 0 };
        int[] dy = { 0, 0, -1, 1 };

        foreach ((int hx, int hy) in knowledge.ActiveHits)
        {
            for (int i = 0; i < 4; i++)
            {
                AddScore(hx + dx[i], hy + dy[i], 20);
            }
        }

        if (candidateScores.Count == 0)
        {
            return null;
        }

        int maxScore = candidateScores.Values.Max();
        List<(int X, int Y)> bestCandidates = candidateScores
            .Where(kvp => kvp.Value == maxScore)
            .Select(kvp => kvp.Key)
            .ToList();

        return bestCandidates[_random.Next(bestCandidates.Count)];
    }

    private (int X, int Y) SelectTargetInHuntMode(AIKnowledge knowledge, int[,] heatmap)
    {
        int minShipStep = knowledge.RemainingShipTypes.Count > 0
            ? Math.Max(1, knowledge.RemainingShipTypes.Min(t => t.Length))
            : 1;

        int parityOffset = knowledge.FirstParty == BoardSide.Opponent ? 0 : 1;

        int bestScore = int.MinValue;
        List<(int X, int Y)> bestCells = new();

        for (int x = 0; x < knowledge.BoardWidth; x++)
        {
            for (int y = 0; y < knowledge.BoardHeight; y++)
            {
                if (knowledge.IsAttacked(x, y))
                {
                    continue;
                }

                int score = heatmap[x, y] * 10;

                // Parity bonus helps locate multi-tile ships faster than uniform guessing
                if (minShipStep > 1 && (x + y + parityOffset) % minShipStep == 0)
                {
                    score += 3;
                }

                if (score > bestScore)
                {
                    bestScore = score;
                    bestCells.Clear();
                    bestCells.Add((x, y));
                }
                else if (score == bestScore)
                {
                    bestCells.Add((x, y));
                }
            }
        }

        return bestCells[_random.Next(bestCells.Count)];
    }

    private static int[,] BuildProbabilityHeatmap(AIKnowledge knowledge)
    {
        int width = knowledge.BoardWidth;
        int height = knowledge.BoardHeight;
        int[,] heatmap = new int[width, height];

        IReadOnlyList<ShipType> shipsToEvaluate = knowledge.RemainingShipTypes.Count > 0
            ? knowledge.RemainingShipTypes
            : new[] { new ShipType("Fallback", 1) };

        foreach (ShipType shipType in shipsToEvaluate)
        {
            if (shipType.IsQuadrant)
            {
                for (int x = 0; x <= width - 2; x++)
                {
                    for (int y = 0; y <= height - 2; y++)
                    {
                        EvaluatePlacement(
                            knowledge,
                            heatmap,
                            new[] { (x, y), (x + 1, y), (x, y + 1), (x + 1, y + 1) });
                    }
                }
            }
            else
            {
                int len = shipType.Length;

                // Horizontal placements
                for (int x = 0; x <= width - len; x++)
                {
                    for (int y = 0; y < height; y++)
                    {
                        (int X, int Y)[] cells = new (int X, int Y)[len];
                        for (int i = 0; i < len; i++)
                        {
                            cells[i] = (x + i, y);
                        }
                        EvaluatePlacement(knowledge, heatmap, cells);
                    }
                }

                // Vertical placements (only distinct when len > 1)
                if (len > 1)
                {
                    for (int x = 0; x < width; x++)
                    {
                        for (int y = 0; y <= height - len; y++)
                        {
                            (int X, int Y)[] cells = new (int X, int Y)[len];
                            for (int i = 0; i < len; i++)
                            {
                                cells[i] = (x, y + i);
                            }
                            EvaluatePlacement(knowledge, heatmap, cells);
                        }
                    }
                }
            }
        }

        return heatmap;
    }

    private static void EvaluatePlacement(
        AIKnowledge knowledge,
        int[,] heatmap,
        (int X, int Y)[] cells)
    {
        int overlappingActiveHits = 0;

        foreach ((int cx, int cy) in cells)
        {
            KnownTileState state = knowledge.GetTileState(cx, cy);
            if (state is KnownTileState.Miss or KnownTileState.Sunk)
            {
                return;
            }

            if (state == KnownTileState.Hit)
            {
                overlappingActiveHits++;
            }
        }

        // Placements covering existing unresolved hits receive higher weight
        int weight = 1 + (overlappingActiveHits * 15);

        foreach ((int cx, int cy) in cells)
        {
            if (knowledge.GetTileState(cx, cy) == KnownTileState.Unknown)
            {
                heatmap[cx, cy] += weight;
            }
        }
    }
}
