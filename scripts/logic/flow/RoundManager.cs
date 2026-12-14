using System;
using SopraVersenken.Model;

namespace SopraVersenken.Logic;

/// <summary>
/// Manages starting-party selection and round transitions during the attack phase.
/// </summary>
public class RoundManager
{
    private readonly Random _random;

    /// <summary>
    /// Initializes a new round manager using the specified or default random number generator.
    /// </summary>
    /// <param name="random">Optional random generator for deterministic unit testing.</param>
    public RoundManager(Random? random = null)
    {
        _random = random ?? Random.Shared;
    }

    /// <summary>
    /// Randomly selects which participant performs the first regular attack in the attack phase.
    /// </summary>
    /// <returns><see cref="BoardSide.Player"/> or <see cref="BoardSide.Opponent"/> with equal probability.</returns>
    public BoardSide SelectStartingParty()
    {
        return _random.Next(2) == 0 ? BoardSide.Player : BoardSide.Opponent;
    }

    /// <summary>
    /// Determines the starting party and initializes round 1 of the attack phase on <paramref name="game"/>.
    /// </summary>
    /// <param name="game">The active game state to transition into round 1.</param>
    /// <returns>The randomly selected starting <see cref="BoardSide"/>.</returns>
    public BoardSide StartInitialRound(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);

        BoardSide firstParty = SelectStartingParty();
        game.StartAttackPhase(firstParty);
        return firstParty;
    }

    /// <summary>
    /// Finishes the current round if both participants have completed their turn and starts the next round.
    /// </summary>
    /// <param name="game">The active game state.</param>
    public void FinishRoundAndAdvance(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        game.StartNextRound();
    }

    /// <summary>
    /// Checks whether both participants have completed their regular turn in the current round.
    /// </summary>
    /// <param name="game">The active game state.</param>
    /// <returns><c>true</c> if both player and AI have acted in this round; otherwise <c>false</c>.</returns>
    public bool IsRoundComplete(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return game.PlayerActedInRound && game.AiActedInRound;
    }

    /// <summary>
    /// Checks whether lightning events are enabled and the configured start round has been reached.
    /// </summary>
    public bool ShouldTriggerLightning(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return game.CurrentPhase == GamePhase.Attack
               && !game.IsFinished
               && game.Config.LightningEnabled
               && game.CurrentRound >= game.Config.LightningStartRound;
    }
}
