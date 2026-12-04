using System;
using SopraVersenken.Model;

namespace SopraVersenken.Logic;

/// <summary>
/// Evaluates victory conditions after regular attacks or lightning events
/// and transitions the match into the finished state once a fleet is completely sunk.
/// </summary>
public class VictoryChecker
{
    /// <summary>
    /// Checks whether either fleet in the active match has been completely sunk
    /// or the match has already ended.
    /// </summary>
    /// <param name="game">The active match state.</param>
    /// <returns><c>true</c> if a victory condition is met; otherwise <c>false</c>.</returns>
    public bool CheckVictory(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);

        if (game.IsFinished)
        {
            return true;
        }

        return CheckVictory(game.PlayerFleet, game.OpponentFleet);
    }

    /// <summary>
    /// Checks whether at least one of the two participant fleets has been completely sunk.
    /// </summary>
    /// <param name="playerFleet">The human player's fleet.</param>
    /// <param name="opponentFleet">The AI opponent's fleet.</param>
    /// <returns><c>true</c> if either fleet is defeated; otherwise <c>false</c>.</returns>
    public bool CheckVictory(Fleet playerFleet, Fleet opponentFleet)
    {
        ArgumentNullException.ThrowIfNull(playerFleet);
        ArgumentNullException.ThrowIfNull(opponentFleet);

        return playerFleet.IsDefeated() || opponentFleet.IsDefeated();
    }

    /// <summary>
    /// Determines the winning participant side for the given match, if a victory condition is met.
    /// </summary>
    /// <param name="game">The active match state.</param>
    /// <returns>
    /// <see cref="BoardSide.Player"/> if all AI ships are sunk, <see cref="BoardSide.Opponent"/> if all player ships are sunk,
    /// or <c>null</c> if neither fleet has been defeated yet.
    /// </returns>
    public BoardSide? GetWinner(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);

        if (game.Winner != null)
        {
            return game.Winner;
        }

        return GetWinner(game.PlayerFleet, game.OpponentFleet);
    }

    /// <summary>
    /// Determines the winning participant side based on the two fleets' sunk status.
    /// </summary>
    /// <param name="playerFleet">The human player's fleet.</param>
    /// <param name="opponentFleet">The AI opponent's fleet.</param>
    /// <returns>
    /// <see cref="BoardSide.Player"/> if the opponent fleet is defeated, <see cref="BoardSide.Opponent"/> if the player fleet is defeated,
    /// or <c>null</c> if no winner exists yet.
    /// </returns>
    public BoardSide? GetWinner(Fleet playerFleet, Fleet opponentFleet)
    {
        ArgumentNullException.ThrowIfNull(playerFleet);
        ArgumentNullException.ThrowIfNull(opponentFleet);

        bool playerDefeated = playerFleet.IsDefeated();
        bool opponentDefeated = opponentFleet.IsDefeated();

        if (opponentDefeated && !playerDefeated)
        {
            return BoardSide.Player;
        }

        if (playerDefeated && !opponentDefeated)
        {
            return BoardSide.Opponent;
        }

        if (playerDefeated && opponentDefeated)
        {
            return BoardSide.Player;
        }

        return null;
    }

    /// <summary>
    /// Checks whether a victory condition is met on <paramref name="game"/> and, if so,
    /// finalizes the match with the determined winner so no further attacks can occur.
    /// </summary>
    /// <param name="game">The active match state.</param>
    /// <returns><c>true</c> if the match is now finished; otherwise <c>false</c>.</returns>
    public bool EvaluateAndFinishIfVictory(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);

        if (game.IsFinished)
        {
            return true;
        }

        BoardSide? winner = GetWinner(game);
        if (winner == null)
        {
            return false;
        }

        game.FinishGame(winner.Value);
        return true;
    }

    /// <summary>
    /// Verifies that the match is still in the active attack phase and no fleet has won yet.
    /// </summary>
    /// <param name="game">The active match state.</param>
    /// <returns><c>true</c> if attacks are permitted; otherwise <c>false</c>.</returns>
    public bool CanExecuteAttack(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return game.CurrentPhase == GamePhase.Attack && !game.IsFinished && !CheckVictory(game);
    }
}
