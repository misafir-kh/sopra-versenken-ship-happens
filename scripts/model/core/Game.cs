using System;
using SopraVersenken.Config;

namespace SopraVersenken.Model;

/// <summary>
/// Central domain state of a single match, holding the board, fleets, active phase,
/// round counter, starting party, current attacker, and match statistics.
/// </summary>
public class Game
{
    public GameConfig Config { get; }
    public Board Board { get; }
    public Fleet PlayerFleet { get; }
    public Fleet OpponentFleet { get; }

    public GamePhase CurrentPhase { get; private set; }
    public int CurrentRound { get; private set; }
    public BoardSide? FirstParty { get; private set; }
    public BoardSide? CurrentAttacker { get; private set; }

    public bool PlayerActedInRound { get; set; }
    public bool AiActedInRound { get; set; }
    public BoardSide? Winner { get; private set; }

    public int PlayerAttacksCount { get; set; }
    public int PlayerHitsCount { get; set; }
    public int AiAttacksCount { get; set; }
    public int AiHitsCount { get; set; }
    public int PlayerLightningStrikes { get; set; }
    public int AiLightningStrikes { get; set; }

    public bool IsFinished => CurrentPhase == GamePhase.Finished;

    /// <summary>
    /// Initializes a new match in the placement phase with round counter set to zero.
    /// </summary>
    /// <param name="config">The active game configuration.</param>
    /// <param name="board">The complete game board containing both halves.</param>
    /// <param name="playerFleet">The human player's fleet.</param>
    /// <param name="opponentFleet">The AI opponent's fleet.</param>
    public Game(GameConfig config, Board board, Fleet playerFleet, Fleet opponentFleet)
    {
        ArgumentNullException.ThrowIfNull(config);
        ArgumentNullException.ThrowIfNull(board);
        ArgumentNullException.ThrowIfNull(playerFleet);
        ArgumentNullException.ThrowIfNull(opponentFleet);

        Config = config;
        Board = board;
        PlayerFleet = playerFleet;
        OpponentFleet = opponentFleet;

        CurrentPhase = GamePhase.Placement;
        CurrentRound = 0;
    }

    /// <summary>
    /// Transitions the match from placement into round 1 of the attack phase with the chosen starting party.
    /// </summary>
    /// <param name="firstParty">The randomly selected party executing the first regular attack in each round.</param>
    /// <exception cref="InvalidOperationException">Thrown when the game is not currently in the placement phase.</exception>
    public void StartAttackPhase(BoardSide firstParty)
    {
        if (CurrentPhase != GamePhase.Placement)
        {
            throw new InvalidOperationException(
                $"Cannot start attack phase while game is in phase {CurrentPhase}.");
        }

        CurrentPhase = GamePhase.Attack;
        CurrentRound = 1;
        FirstParty = firstParty;
        CurrentAttacker = firstParty;
        PlayerActedInRound = false;
        AiActedInRound = false;
    }

    /// <summary>
    /// Advances the match to the next round and resets per-round turn flags while keeping <see cref="FirstParty"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Thrown when the game is not in the attack phase or has no starting party.</exception>
    public void StartNextRound()
    {
        if (CurrentPhase != GamePhase.Attack || FirstParty == null)
        {
            throw new InvalidOperationException("Cannot start a new round outside an active attack phase.");
        }

        CurrentRound++;
        PlayerActedInRound = false;
        AiActedInRound = false;
        CurrentAttacker = FirstParty.Value;
    }

    /// <summary>
    /// Sets the active attacker for the current turn.
    /// </summary>
    /// <param name="attacker">The side whose turn is now active.</param>
    /// <exception cref="InvalidOperationException">Thrown when the game is not in the attack phase.</exception>
    public void SetCurrentAttacker(BoardSide attacker)
    {
        if (CurrentPhase != GamePhase.Attack)
        {
            throw new InvalidOperationException("Cannot switch attacker outside the attack phase.");
        }

        CurrentAttacker = attacker;
    }

    /// <summary>
    /// Marks the match as finished and records the winning party.
    /// </summary>
    /// <param name="winner">The side that sank the entire opposing fleet.</param>
    public void FinishGame(BoardSide winner)
    {
        Winner = winner;
        CurrentPhase = GamePhase.Finished;
        CurrentAttacker = null;
    }

/// <summary>
    /// Restores the complete match progression state from a validated save snapshot.
    /// </summary>
    public void RestoreState(
        GamePhase phase,
        int currentRound,
        BoardSide? firstParty,
        BoardSide? currentAttacker,
        bool playerActedInRound,
        bool aiActedInRound,
        BoardSide? winner,
        int playerAttacksCount,
        int playerHitsCount,
        int aiAttacksCount,
        int aiHitsCount,
        int playerLightningStrikes,
        int aiLightningStrikes)
    {
        if (phase == GamePhase.Placement && currentRound != 0)
        {
            throw new InvalidOperationException("Placement phase must have round 0.");
        }

        if (phase == GamePhase.Attack && (currentRound < 1 || firstParty == null || currentAttacker == null))
        {
            throw new InvalidOperationException("Attack phase requires round >= 1, FirstParty, and CurrentAttacker.");
        }

        if (phase == GamePhase.Finished && winner == null)
        {
            throw new InvalidOperationException("Finished match requires a valid Winner.");
        }

        CurrentPhase = phase;
        CurrentRound = currentRound;
        FirstParty = firstParty;
        CurrentAttacker = phase == GamePhase.Finished ? null : currentAttacker;
        PlayerActedInRound = playerActedInRound;
        AiActedInRound = aiActedInRound;
        Winner = phase == GamePhase.Finished ? winner : null;

        PlayerAttacksCount = Math.Max(0, playerAttacksCount);
        PlayerHitsCount = Math.Max(0, playerHitsCount);
        AiAttacksCount = Math.Max(0, aiAttacksCount);
        AiHitsCount = Math.Max(0, aiHitsCount);
        PlayerLightningStrikes = Math.Max(0, playerLightningStrikes);
        AiLightningStrikes = Math.Max(0, aiLightningStrikes);
    }
}
