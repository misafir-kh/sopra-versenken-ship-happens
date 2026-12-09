using System;
using SopraVersenken.Model;

namespace SopraVersenken.Logic;

/// <summary>
/// Manages active attacker turns, extra attacks after hits, turn switching after misses,
/// and round progression during the attack phase.
/// </summary>
public class TurnManager
{
    /// <summary>
    /// Gets the round manager used to check round completion and start subsequent rounds.
    /// </summary>
    public RoundManager RoundManager { get; }

    /// <summary>
    /// Initializes a new turn manager using the specified or default <see cref="RoundManager"/>.
    /// </summary>
    /// <param name="roundManager">Optional round manager instance.</param>
    public TurnManager(RoundManager? roundManager = null)
    {
        RoundManager = roundManager ?? new RoundManager();
    }

    /// <summary>
    /// Sets <paramref name="attacker"/> as the active attacker for the current turn.
    /// </summary>
    /// <param name="game">The active match state.</param>
    /// <param name="attacker">The side starting its turn.</param>
    /// <exception cref="InvalidOperationException">Thrown when the match is not in the attack phase.</exception>
    public void StartTurn(Game game, BoardSide attacker)
    {
        ArgumentNullException.ThrowIfNull(game);

        if (game.CurrentPhase != GamePhase.Attack || game.IsFinished)
        {
            throw new InvalidOperationException("Cannot start a turn when the match is not in the attack phase.");
        }

        game.SetCurrentAttacker(attacker);
    }

    /// <summary>
    /// Marks <paramref name="attacker"/> as having completed its regular turn in the current round.
    /// </summary>
    /// <param name="game">The active match state.</param>
    /// <param name="attacker">The side whose regular turn ended.</param>
    public void FinishTurn(Game game, BoardSide attacker)
    {
        ArgumentNullException.ThrowIfNull(game);

        if (attacker == BoardSide.Player)
        {
            game.PlayerActedInRound = true;
        }
        else
        {
            game.AiActedInRound = true;
        }
    }

    /// <summary>
    /// Switches the active attacker on <paramref name="game"/> to the opposing participant.
    /// </summary>
    /// <param name="game">The active match state.</param>
    /// <returns>The newly active <see cref="BoardSide"/>.</returns>
    /// <exception cref="InvalidOperationException">Thrown when no active attacker is currently set.</exception>
    public BoardSide SwitchAttacker(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);

        if (game.CurrentPhase != GamePhase.Attack || game.CurrentAttacker == null)
        {
            throw new InvalidOperationException("Cannot switch attacker outside an active turn.");
        }

        BoardSide nextAttacker = game.CurrentAttacker.Value == BoardSide.Player
            ? BoardSide.Opponent
            : BoardSide.Player;

        game.SetCurrentAttacker(nextAttacker);
        return nextAttacker;
    }

    /// <summary>
    /// Updates match statistics, grants extra turns on hits, switches turns on misses,
    /// and advances the round once both participants have completed their turn.
    /// </summary>
    /// <param name="game">The active match state.</param>
    /// <param name="attackerSide">The side that performed the attack.</param>
    /// <param name="outcome">The evaluated outcome of the attack.</param>
    /// <param name="isDefenderFleetSunk"><c>true</c> if all defending ships have now been sunk.</param>
    /// <returns>A <see cref="TurnTransitionResult"/> describing the resulting state change.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the match is not in the attack phase or <paramref name="attackerSide"/> is not the active attacker.
    /// </exception>
    public TurnTransitionResult ProcessAttackResult(
        Game game,
        BoardSide attackerSide,
        AttackOutcome outcome,
        bool isDefenderFleetSunk = false)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(outcome);

        if (game.CurrentPhase != GamePhase.Attack || game.IsFinished)
        {
            throw new InvalidOperationException("Cannot process attacks when the game is not in the attack phase.");
        }

        if (game.CurrentAttacker != attackerSide)
        {
            throw new InvalidOperationException(
                $"It is currently {game.CurrentAttacker}'s turn, not {attackerSide}'s.");
        }

        RecordAttackStatistics(game, attackerSide, outcome.IsHit);

        // Hit: either end match immediately or grant another attack within the same round
        if (outcome.IsHit)
        {
            if (isDefenderFleetSunk)
            {
                game.FinishGame(attackerSide);
                return new TurnTransitionResult(
                    attackerSide,
                    outcome,
                    grantsExtraTurn: false,
                    roundAdvanced: false,
                    isMatchFinished: true,
                    nextAttacker: null,
                    currentRound: game.CurrentRound);
            }

            return new TurnTransitionResult(
                attackerSide,
                outcome,
                grantsExtraTurn: true,
                roundAdvanced: false,
                isMatchFinished: false,
                nextAttacker: attackerSide,
                currentRound: game.CurrentRound);
        }

        // Miss: current party finishes its regular turn in this round
        FinishTurn(game, attackerSide);

        if (RoundManager.IsRoundComplete(game))
        {
            RoundManager.FinishRoundAndAdvance(game);
            return new TurnTransitionResult(
                attackerSide,
                outcome,
                grantsExtraTurn: false,
                roundAdvanced: true,
                isMatchFinished: false,
                nextAttacker: game.CurrentAttacker,
                currentRound: game.CurrentRound);
        }

        BoardSide nextAttacker = SwitchAttacker(game);
        return new TurnTransitionResult(
            attackerSide,
            outcome,
            grantsExtraTurn: false,
            roundAdvanced: false,
            isMatchFinished: false,
            nextAttacker: nextAttacker,
            currentRound: game.CurrentRound);
    }

    private static void RecordAttackStatistics(Game game, BoardSide attackerSide, bool isHit)
    {
        if (attackerSide == BoardSide.Player)
        {
            game.PlayerAttacksCount++;
            if (isHit)
            {
                game.PlayerHitsCount++;
            }
        }
        else
        {
            game.AiAttacksCount++;
            if (isHit)
            {
                game.AiHitsCount++;
            }
        }
    }
}
