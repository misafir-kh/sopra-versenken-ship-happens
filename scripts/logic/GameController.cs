using System;
using SopraVersenken.Model;

namespace SopraVersenken.Logic;

/// <summary>
/// Central coordinator connecting the match state, flow/turn management, placement managers,
/// attack resolution, victory evaluation, and AI actions.
/// </summary>
public class GameController
{
    /// <summary>
    /// Gets the central match state controlled by this instance.
    /// </summary>
    public Game Game { get; }

    /// <summary>
    /// Gets the flow manager coordinating phase, round, and turn transitions.
    /// </summary>
    public GameFlowManager FlowManager { get; }

    /// <summary>
    /// Gets the player's fleet placement manager.
    /// </summary>
    public PlacementManager PlayerPlacementManager { get; }

    /// <summary>
    /// Gets the AI opponent's fleet placement manager.
    /// </summary>
    public PlacementManager AiPlacementManager { get; }

    /// <summary>
    /// Gets the attack manager responsible for validating and evaluating attacks.
    /// </summary>
    public AttackManager AttackManager { get; }

    /// <summary>
    /// Gets the victory checker used to detect and finalize match completion.
    /// </summary>
    public VictoryChecker VictoryChecker { get; }

    /// <summary>
    /// Gets the optional AI controller used for automated AI decisions.
    /// </summary>
    public AIController? AiController { get; }

    /// <summary>
    /// Initializes a new <see cref="GameController"/> for the given match and logic managers.
    /// </summary>
    public GameController(
        Game game,
        PlacementManager playerPlacementManager,
        PlacementManager aiPlacementManager,
        AttackManager? attackManager = null,
        GameFlowManager? flowManager = null,
        AIController? aiController = null,
        VictoryChecker? victoryChecker = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(playerPlacementManager);
        ArgumentNullException.ThrowIfNull(aiPlacementManager);

        Game = game;
        PlayerPlacementManager = playerPlacementManager;
        AiPlacementManager = aiPlacementManager;
        AttackManager = attackManager ?? new AttackManager(game.Board, game.PlayerFleet, game.OpponentFleet);
        VictoryChecker = victoryChecker ?? new VictoryChecker();
        FlowManager = flowManager ?? new GameFlowManager(victoryChecker: VictoryChecker);
        AiController = aiController;
    }

    /// <summary>
    /// Ensures the match starts cleanly in the placement phase.
    /// </summary>
    public void StartGame()
    {
        FlowManager.StartPlacementPhase(Game);
    }

    /// <summary>
    /// Confirms that both fleets are ready and transitions the match into round 1 of the attack phase.
    /// </summary>
    /// <returns>The randomly selected starting <see cref="BoardSide"/>.</returns>
    public BoardSide ConfirmPlacementAndStartAttack()
    {
        return FlowManager.StartAttackPhase(Game, PlayerPlacementManager, AiPlacementManager);
    }

    /// <summary>
    /// Executes a regular attack by the human player on (<paramref name="x"/>, <paramref name="y"/>)
    /// if the match is active, it is currently the player's turn, and the target tile is valid.
    /// </summary>
    /// <param name="x">The zero-based column index on the opponent's board half.</param>
    /// <param name="y">The zero-based row index on the opponent's board half.</param>
    /// <returns>
    /// A <see cref="TurnTransitionResult"/> if the attack was executed; otherwise <c>null</c>
    /// when the match has already ended, it is not the player's turn, or the target tile cannot be attacked.
    /// </returns>
    public TurnTransitionResult? HandlePlayerAttack(int x, int y)
    {
        if (!VictoryChecker.CanExecuteAttack(Game) || Game.CurrentAttacker != BoardSide.Player)
        {
            return null;
        }

        if (!AttackManager.TryExecuteAttack(BoardSide.Player, x, y, out AttackOutcome? outcome) || outcome == null)
        {
            return null;
        }

        bool isOpponentDefeated = VictoryChecker.GetWinner(Game) == BoardSide.Player;
        return FlowManager.TurnManager.ProcessAttackResult(
            Game,
            BoardSide.Player,
            outcome,
            isOpponentDefeated);
    }

    /// <summary>
    /// Executes a regular attack by the AI opponent on (<paramref name="x"/>, <paramref name="y"/>)
    /// if the match is active, it is currently the AI's turn, and the target tile is valid.
    /// </summary>
    /// <param name="x">The zero-based column index on the player's board half.</param>
    /// <param name="y">The zero-based row index on the player's board half.</param>
    /// <returns>
    /// A <see cref="TurnTransitionResult"/> if the attack was executed; otherwise <c>null</c>
    /// when the match has already ended, it is not the AI's turn, or the target tile cannot be attacked.
    /// </returns>
    public TurnTransitionResult? ExecuteAiAttack(int x, int y)
    {
        if (!VictoryChecker.CanExecuteAttack(Game) || Game.CurrentAttacker != BoardSide.Opponent)
        {
            return null;
        }

        if (!AttackManager.TryExecuteAttack(BoardSide.Opponent, x, y, out AttackOutcome? outcome) || outcome == null)
        {
            return null;
        }

        bool isPlayerDefeated = VictoryChecker.GetWinner(Game) == BoardSide.Opponent;
        return FlowManager.TurnManager.ProcessAttackResult(
            Game,
            BoardSide.Opponent,
            outcome,
            isPlayerDefeated);
    }

    /// <summary>
    /// Evaluates victory conditions immediately (e.g. after automatic lightning strikes)
    /// and locks the match if a fleet has been completely sunk.
    /// </summary>
    /// <returns><c>true</c> if the match ended with a winner; otherwise <c>false</c>.</returns>
    public bool CheckAndApplyVictory()
    {
        return VictoryChecker.EvaluateAndFinishIfVictory(Game);
    }
}
