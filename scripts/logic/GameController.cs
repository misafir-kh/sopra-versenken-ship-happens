using System;
using SopraVersenken.Model;

namespace SopraVersenken.Logic;

/// <summary>
/// Central coordinator connecting the match state, flow/turn management, placement managers,
/// attack resolution, and AI actions.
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
        AIController? aiController = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(playerPlacementManager);
        ArgumentNullException.ThrowIfNull(aiPlacementManager);

        Game = game;
        PlayerPlacementManager = playerPlacementManager;
        AiPlacementManager = aiPlacementManager;
        AttackManager = attackManager ?? new AttackManager(game.Board, game.PlayerFleet, game.OpponentFleet);
        FlowManager = flowManager ?? new GameFlowManager();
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
    /// if it is currently the player's turn and the target tile is valid.
    /// </summary>
    /// <param name="x">The zero-based column index on the opponent's board half.</param>
    /// <param name="y">The zero-based row index on the opponent's board half.</param>
    /// <returns>
    /// A <see cref="TurnTransitionResult"/> if the attack was executed; otherwise <c>null</c>
    /// when it is not the player's turn or the target tile cannot be attacked.
    /// </returns>
    public TurnTransitionResult? HandlePlayerAttack(int x, int y)
    {
        if (Game.CurrentPhase != GamePhase.Attack || Game.IsFinished || Game.CurrentAttacker != BoardSide.Player)
        {
            return null;
        }

        if (!AttackManager.TryExecuteAttack(BoardSide.Player, x, y, out AttackOutcome? outcome) || outcome == null)
        {
            return null;
        }

        bool isOpponentDefeated = Game.OpponentFleet.IsDefeated();
        return FlowManager.TurnManager.ProcessAttackResult(
            Game,
            BoardSide.Player,
            outcome,
            isOpponentDefeated);
    }

    /// <summary>
    /// Executes a regular attack by the AI opponent on (<paramref name="x"/>, <paramref name="y"/>)
    /// if it is currently the AI's turn and the target tile is valid.
    /// </summary>
    /// <param name="x">The zero-based column index on the player's board half.</param>
    /// <param name="y">The zero-based row index on the player's board half.</param>
    /// <returns>
    /// A <see cref="TurnTransitionResult"/> if the attack was executed; otherwise <c>null</c>
    /// when it is not the AI's turn or the target tile cannot be attacked.
    /// </returns>
    public TurnTransitionResult? ExecuteAiAttack(int x, int y)
    {
        if (Game.CurrentPhase != GamePhase.Attack || Game.IsFinished || Game.CurrentAttacker != BoardSide.Opponent)
        {
            return null;
        }

        if (!AttackManager.TryExecuteAttack(BoardSide.Opponent, x, y, out AttackOutcome? outcome) || outcome == null)
        {
            return null;
        }

        bool isPlayerDefeated = Game.PlayerFleet.IsDefeated();
        return FlowManager.TurnManager.ProcessAttackResult(
            Game,
            BoardSide.Opponent,
            outcome,
            isPlayerDefeated);
    }
}
