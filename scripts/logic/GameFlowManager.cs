using System;
using SopraVersenken.Model;

namespace SopraVersenken.Logic;

/// <summary>
/// Controls high-level phase transitions between placement, attack rounds, turns, victory evaluation, and match completion.
/// </summary>
public class GameFlowManager
{
    /// <summary>
    /// Gets the round manager used to select the starting party and advance rounds.
    /// </summary>
    public RoundManager RoundManager { get; }

    /// <summary>
    /// Gets the turn manager used to handle turn switches and extra attacks during combat.
    /// </summary>
    public TurnManager TurnManager { get; }

    /// <summary>
    /// Gets the victory checker used to evaluate end-of-game conditions.
    /// </summary>
    public VictoryChecker VictoryChecker { get; }

    /// <summary>
    /// Initializes a new game flow manager with the given or default managers.
    /// </summary>
    /// <param name="roundManager">Optional round manager instance.</param>
    /// <param name="turnManager">Optional turn manager instance.</param>
    /// <param name="victoryChecker">Optional victory checker instance.</param>
    public GameFlowManager(
        RoundManager? roundManager = null,
        TurnManager? turnManager = null,
        VictoryChecker? victoryChecker = null)
    {
        RoundManager = roundManager ?? new RoundManager();
        TurnManager = turnManager ?? new TurnManager(RoundManager);
        VictoryChecker = victoryChecker ?? new VictoryChecker();
    }

    /// <summary>
    /// Verifies that a newly created match starts in the placement phase.
    /// </summary>
    /// <param name="game">The active game state.</param>
    /// <exception cref="InvalidOperationException">Thrown when the game is not in <see cref="GamePhase.Placement"/>.</exception>
    public void StartPlacementPhase(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);

        if (game.CurrentPhase != GamePhase.Placement)
        {
            throw new InvalidOperationException(
                $"Expected game to start in Placement phase, but found {game.CurrentPhase}.");
        }
    }

    /// <summary>
    /// Validates that both fleets are fully placed and confirmed, then switches the match
    /// into round 1 of the attack phase with a randomly selected starting party.
    /// </summary>
    /// <param name="game">The active game state.</param>
    /// <param name="playerPlacement">The player's placement manager.</param>
    /// <param name="aiPlacement">The AI opponent's placement manager.</param>
    /// <returns>The randomly selected starting <see cref="BoardSide"/>.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when either fleet is incomplete, unconfirmed, or the game is not in the placement phase.
    /// </exception>
    public BoardSide StartAttackPhase(
        Game game,
        PlacementManager playerPlacement,
        PlacementManager aiPlacement)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(playerPlacement);
        ArgumentNullException.ThrowIfNull(aiPlacement);

        if (!playerPlacement.IsConfirmed || !playerPlacement.CheckAllShipsPlaced())
        {
            throw new InvalidOperationException(
                "Player fleet must be completely placed and confirmed before starting the attack phase.");
        }

        if (!aiPlacement.IsConfirmed || !aiPlacement.CheckAllShipsPlaced())
        {
            throw new InvalidOperationException(
                "AI fleet must be completely placed and confirmed before starting the attack phase.");
        }

        return RoundManager.StartInitialRound(game);
    }

    /// <summary>
    /// Starts the next round of the attack phase.
    /// </summary>
    /// <param name="game">The active game state.</param>
    public void StartNewRound(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        RoundManager.FinishRoundAndAdvance(game);
    }

    /// <summary>
    /// Evaluates victory conditions on <paramref name="game"/> and finishes the match if a fleet is completely sunk.
    /// </summary>
    /// <param name="game">The active game state.</param>
    /// <returns><c>true</c> if a participant won and the match ended; otherwise <c>false</c>.</returns>
    public bool EvaluateVictory(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return VictoryChecker.EvaluateAndFinishIfVictory(game);
    }

    /// <summary>
    /// Transitions the match into the finished state with the given winner.
    /// </summary>
    /// <param name="game">The active game state.</param>
    /// <param name="winner">The winning participant side.</param>
    public void FinishGame(Game game, BoardSide winner)
    {
        ArgumentNullException.ThrowIfNull(game);
        game.FinishGame(winner);
    }
}
