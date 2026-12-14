using System;
using System.Threading;
using System.Threading.Tasks;
using SopraVersenken.Model;
using SopraVersenken.Network;

namespace SopraVersenken.Logic;

/// <summary>
/// Controls high-level phase transitions between placement, attack rounds, turns,
/// lightning service round triggers, victory evaluation, and match completion.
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
    /// Gets the lightning service used to query the external WebSocket server at the start of qualifying rounds.
    /// </summary>
    public LightningService LightningService { get; }

    /// <summary>
    /// Initializes a new game flow manager with the given or default managers.
    /// </summary>
    public GameFlowManager(
        RoundManager? roundManager = null,
        TurnManager? turnManager = null,
        VictoryChecker? victoryChecker = null,
        LightningService? lightningService = null)
    {
        RoundManager = roundManager ?? new RoundManager();
        TurnManager = turnManager ?? new TurnManager(RoundManager);
        VictoryChecker = victoryChecker ?? new VictoryChecker();
        LightningService = lightningService ?? new LightningService();
    }

    /// <summary>
    /// Verifies that a newly created match starts in the placement phase.
    /// </summary>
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
    public void StartNewRound(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        RoundManager.FinishRoundAndAdvance(game);
    }

    /// <summary>
    /// Requests lightning events from the WebSocket server for the active round if enabled and start round is reached.
    /// </summary>
    public Task<RoundLightningResult> RequestLightningEventsForCurrentRoundAsync(
        Game game,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);
        return LightningService.RequestEventsAsync(game, cancellationToken);
    }

    /// <summary>
    /// Queries lightning events for the current round, automatically executes any granted strikes
    /// on the affected board halves, updates match statistics and AI observations, and evaluates victory.
    /// </summary>
    public async Task<RoundLightningExecutionResult> ProcessRoundStartLightningAsync(
        Game game,
        AttackManager attackManager,
        AIKnowledge? aiKnowledge = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(attackManager);

        if (game.CurrentPhase != GamePhase.Attack || game.IsFinished)
        {
            return RoundLightningExecutionResult.Skipped(game.CurrentRound);
        }

        RoundLightningResult serverResult = await RequestLightningEventsForCurrentRoundAsync(
                game,
                cancellationToken)
            .ConfigureAwait(false);

        MultiAttackOutcome? playerStrikeOutcome = null;
        MultiAttackOutcome? aiStrikeOutcome = null;

        if (serverResult.PlayerEvent.IsStrike)
        {
            playerStrikeOutcome = attackManager.ExecuteLightningStrike(serverResult.PlayerEvent);
            game.PlayerLightningStrikes++;

            if (aiKnowledge != null)
            {
                foreach (AttackOutcome tileOutcome in playerStrikeOutcome.TileOutcomes)
                {
                    aiKnowledge.RecordAttack(
                        tileOutcome.TargetTile.X,
                        tileOutcome.TargetTile.Y,
                        tileOutcome.IsHit,
                        tileOutcome.IsNewlySunk,
                        tileOutcome.IsNewlySunk ? tileOutcome.HitShip?.Type : null);
                }
            }
        }

        if (serverResult.AiEvent.IsStrike)
        {
            aiStrikeOutcome = attackManager.ExecuteLightningStrike(serverResult.AiEvent);
            game.AiLightningStrikes++;
        }

        bool isMatchFinished = VictoryChecker.EvaluateAndFinishIfVictory(game);
        return new RoundLightningExecutionResult(
            game.CurrentRound,
            serverResult,
            playerStrikeOutcome,
            aiStrikeOutcome,
            isMatchFinished,
            game.Winner);
    }

    /// <summary>
    /// Evaluates victory conditions on <paramref name="game"/> and finishes the match if a fleet is completely sunk.
    /// </summary>
    public bool EvaluateVictory(Game game)
    {
        ArgumentNullException.ThrowIfNull(game);
        return VictoryChecker.EvaluateAndFinishIfVictory(game);
    }

    /// <summary>
    /// Transitions the match into the finished state with the given winner.
    /// </summary>
    public void FinishGame(Game game, BoardSide winner)
    {
        ArgumentNullException.ThrowIfNull(game);
        game.FinishGame(winner);
    }
}
