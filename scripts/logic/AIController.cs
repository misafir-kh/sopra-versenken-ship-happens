using System;
using SopraVersenken.Model;

namespace SopraVersenken.Logic;

/// <summary>
/// Controls automated AI actions including rule-compliant hidden fleet placement and target selection.
/// </summary>
public class AIController
{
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
        PlacementManager placementManager = new(board.OpponentHalf, aiFleet);
        placementManager.PlaceFleetRandomly(_random);
        placementManager.ConfirmPlacement();
        return placementManager;
    }
}