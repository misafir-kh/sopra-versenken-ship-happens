using System;
using System.Collections.Generic;
using System.Linq;
using SopraVersenken.Model;

namespace SopraVersenken.Logic;

/// <summary>
/// Controls automated AI actions including rule-compliant hidden fleet placement and target selection.
/// </summary>
public class AIController
{
    private const int MaxPlacementAttempts = 100;
    private readonly Random _random;

    /// <summary>
    /// Initializes a new AI controller with an optional random generator (useful for deterministic testing).
    /// </summary>
    /// <param name="random">Optional <see cref="Random"/> instance; defaults to <see cref="Random.Shared"/>.</param>
    public AIController(Random? random = null)
    {
        _random = random ?? Random.Shared;
    }

    /// <summary>
    /// Automatically and legally places all ships of the AI's fleet on the opponent's board half.
    /// </summary>
    /// <param name="board">The complete game board.</param>
    /// <param name="aiFleet">The AI opponent's fleet (<see cref="BoardSide.Opponent"/>).</param>
    /// <returns>The confirmed <see cref="PlacementManager"/> for the AI's fleet.</returns>
    public PlacementManager PlaceFleet(Board board, Fleet aiFleet)
    {
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(aiFleet);

        if (aiFleet.Side != BoardSide.Opponent)
        {
            throw new ArgumentException("AI fleet must belong to BoardSide.Opponent.", nameof(aiFleet));
        }

        BoardHalf aiHalf = board.OpponentHalf;
        PlacementManager placementManager = new(aiHalf, aiFleet);

        // Place larger ships first to minimize dead-end board configurations
        List<Ship> orderedShips = aiFleet.Ships
            .OrderByDescending(ship => ship.Type.TileCount)
            .ToList();

        for (int attempt = 0; attempt < MaxPlacementAttempts; attempt++)
        {
            placementManager.ResetPlacements();
            bool allPlaced = true;

            foreach (Ship ship in orderedShips)
            {
                if (!TryPlaceShipRandomly(placementManager, ship))
                {
                    allPlaced = false;
                    break;
                }
            }

            if (allPlaced && placementManager.CheckAllShipsPlaced())
            {
                placementManager.ConfirmPlacement();
                return placementManager;
            }
        }

        throw new InvalidOperationException($"AI failed to find a valid fleet placement after {MaxPlacementAttempts} attempts.");
    }

    private bool TryPlaceShipRandomly(PlacementManager placementManager, Ship ship)
    {
        BoardHalf half = placementManager.Half;
        List<(int X, int Y, Orientation Orientation)> candidates = new(half.Width * half.Height * 2);

        for (int x = 0; x < half.Width; x++)
        {
            for (int y = 0; y < half.Height; y++)
            {
                candidates.Add((x, y, Orientation.Horizontal));
                if (!ship.Type.IsQuadrant)
                {
                    candidates.Add((x, y, Orientation.Vertical));
                }
            }
        }

        // Fisher-Yates shuffle for unbiased random selection
        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = _random.Next(i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }

        foreach ((int x, int y, Orientation orientation) in candidates)
        {
            if (placementManager.PlaceShip(ship, x, y, orientation))
            {
                return true;
            }
        }

        return false;
    }
}
