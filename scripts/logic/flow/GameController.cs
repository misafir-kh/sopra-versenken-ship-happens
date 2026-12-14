using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using SopraVersenken.Model;
using SopraVersenken.Network;

namespace SopraVersenken.Logic;

/// <summary>
/// Central coordinator connecting the match state, flow/turn management, placement managers,
/// attack resolution, victory evaluation, lightning server queries, and AI actions.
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
    /// Gets the AI controller used for automated AI placement and target selection.
    /// </summary>
    public AIController AiController { get; }

    /// <summary>
    /// Gets the AI's permitted observation knowledge base.
    /// </summary>
    public AIKnowledge AiKnowledge { get; }

    /// <summary>
    /// Gets the most recently fetched round lightning result, if any.
    /// </summary>
    public RoundLightningResult? LastRoundLightningResult { get; private set; }

    /// <summary>
    /// Gets the most recently executed round-start lightning evaluation, if any.
    /// </summary>
    public RoundLightningExecutionResult? LastRoundLightningExecution { get; private set; }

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
        VictoryChecker? victoryChecker = null,
        LightningService? lightningService = null)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(playerPlacementManager);
        ArgumentNullException.ThrowIfNull(aiPlacementManager);

        Game = game;
        PlayerPlacementManager = playerPlacementManager;
        AiPlacementManager = aiPlacementManager;
        AttackManager = attackManager ?? new AttackManager(game.Board, game.PlayerFleet, game.OpponentFleet);
        VictoryChecker = victoryChecker ?? flowManager?.VictoryChecker ?? new VictoryChecker();
        FlowManager = flowManager ?? new GameFlowManager(victoryChecker: VictoryChecker, lightningService: lightningService);
        AiController = aiController ?? new AIController();
        AiKnowledge = new AIKnowledge(game.Config, game.FirstParty);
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
        BoardSide startingParty = FlowManager.StartAttackPhase(Game, PlayerPlacementManager, AiPlacementManager);
        AiKnowledge.SetFirstParty(startingParty);
        return startingParty;
    }

    /// <summary>
    /// Requests lightning events from the server for the current round (when enabled and start round is reached)
    /// and stores the outcome in <see cref="LastRoundLightningResult"/>.
    /// </summary>
    public async Task<RoundLightningResult> RequestLightningForCurrentRoundAsync(
        CancellationToken cancellationToken = default)
    {
        RoundLightningResult result = await FlowManager
            .RequestLightningEventsForCurrentRoundAsync(Game, cancellationToken)
            .ConfigureAwait(false);

        LastRoundLightningResult = result;
        return result;
    }

    /// <summary>
    /// Requests and executes round-start lightning events for both participants, updates statistics
    /// and <see cref="AiKnowledge"/>, and checks immediate victory conditions.
    /// </summary>
    public async Task<RoundLightningExecutionResult> ProcessRoundStartLightningAsync(
        CancellationToken cancellationToken = default)
    {
        RoundLightningExecutionResult execution = await FlowManager
            .ProcessRoundStartLightningAsync(Game, AttackManager, AiKnowledge, cancellationToken)
            .ConfigureAwait(false);

        LastRoundLightningResult = execution.ServerResult;
        LastRoundLightningExecution = execution;
        return execution;
    }

    /// <summary>
    /// Executes a regular attack by the human player on (<paramref name="x"/>, <paramref name="y"/>)
    /// if the match is active, it is currently the player's turn, and the target tile is valid.
    /// </summary>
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

        MultiAttackOutcome? specialAbilityOutcome = AttackManager.ExecuteQuadrantSunkSpecialAbility(
            BoardSide.Player,
            outcome.HitShip,
            outcome.IsNewlySunk);

        bool isOpponentDefeated = VictoryChecker.GetWinner(Game) == BoardSide.Player;
        TurnTransitionResult transition = FlowManager.TurnManager.ProcessAttackResult(
            Game,
            BoardSide.Player,
            outcome,
            isOpponentDefeated);

        return new TurnTransitionResult(
            transition.Attacker,
            transition.Outcome,
            transition.GrantsExtraTurn,
            transition.RoundAdvanced,
            transition.IsMatchFinished,
            transition.NextAttacker,
            transition.CurrentRound,
            specialAbilityOutcome);
    }

    /// <summary>
    /// Executes a regular attack by the AI opponent on (<paramref name="x"/>, <paramref name="y"/>)
    /// if the match is active, it is currently the AI's turn, and the target tile is valid.
    /// </summary>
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

        AiKnowledge.RecordAttackOutcome(outcome);

        MultiAttackOutcome? specialAbilityOutcome = AttackManager.ExecuteQuadrantSunkSpecialAbility(
            BoardSide.Opponent,
            outcome.HitShip,
            outcome.IsNewlySunk);

        if (specialAbilityOutcome != null)
        {
            foreach (AttackOutcome tileOutcome in specialAbilityOutcome.TileOutcomes)
            {
                AiKnowledge.RecordAttack(
                    tileOutcome.TargetTile.X,
                    tileOutcome.TargetTile.Y,
                    tileOutcome.IsHit,
                    tileOutcome.IsNewlySunk,
                    tileOutcome.IsNewlySunk ? tileOutcome.HitShip?.Type : null);
            }
        }

        bool isPlayerDefeated = VictoryChecker.GetWinner(Game) == BoardSide.Opponent;
        TurnTransitionResult transition = FlowManager.TurnManager.ProcessAttackResult(
            Game,
            BoardSide.Opponent,
            outcome,
            isPlayerDefeated);

        return new TurnTransitionResult(
            transition.Attacker,
            transition.Outcome,
            transition.GrantsExtraTurn,
            transition.RoundAdvanced,
            transition.IsMatchFinished,
            transition.NextAttacker,
            transition.CurrentRound,
            specialAbilityOutcome);
    }

    /// <summary>
    /// Selects the AI's next target using only <see cref="AiKnowledge"/> and executes a single regular attack.
    /// </summary>
    public TurnTransitionResult? ExecuteSingleAiAttack()
    {
        if (!VictoryChecker.CanExecuteAttack(Game) || Game.CurrentAttacker != BoardSide.Opponent)
        {
            return null;
        }

        if (!AiKnowledge.HasUnattackedTiles())
        {
            return null;
        }

        (int x, int y) = AiController.SelectTarget(AiKnowledge);
        return ExecuteAiAttack(x, y);
    }

    /// <summary>
    /// Executes the AI's complete regular turn (attacking again on hits until a miss or victory).
    /// </summary>
    public IReadOnlyList<TurnTransitionResult> ExecuteAiTurn()
    {
        List<TurnTransitionResult> results = new();

        while (VictoryChecker.CanExecuteAttack(Game) && Game.CurrentAttacker == BoardSide.Opponent)
        {
            TurnTransitionResult? step = ExecuteSingleAiAttack();
            if (step == null)
            {
                break;
            }

            results.Add(step);

            if (!step.GrantsExtraTurn || step.IsMatchFinished)
            {
                break;
            }
        }

        return results;
    }

    /// <summary>
    /// Evaluates victory conditions immediately (e.g. after automatic lightning strikes)
    /// and locks the match if a fleet has been completely sunk.
    /// </summary>
    public bool CheckAndApplyVictory()
    {
        return VictoryChecker.EvaluateAndFinishIfVictory(Game);
    }
}
