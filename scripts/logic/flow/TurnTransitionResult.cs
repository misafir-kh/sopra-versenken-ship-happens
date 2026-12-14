using System;
using SopraVersenken.Model;

namespace SopraVersenken.Logic;

/// <summary>
/// Describes the state transition resulting from processing a single attack during the attack phase.
/// </summary>
public class TurnTransitionResult
{
    /// <summary>
    /// Gets the participant side that executed the attack.
    /// </summary>
    public BoardSide Attacker { get; }

    /// <summary>
    /// Gets the evaluated outcome of the executed attack.
    /// </summary>
    public AttackOutcome Outcome { get; }

    /// <summary>
    /// Gets a value indicating whether the attacker earned an extra attack in the current round due to a hit.
    /// </summary>
    public bool GrantsExtraTurn { get; }

    /// <summary>
    /// Gets a value indicating whether both participants finished their turns and the round counter advanced.
    /// </summary>
    public bool RoundAdvanced { get; }

    /// <summary>
    /// Gets a value indicating whether the attack ended the match.
    /// </summary>
    public bool IsMatchFinished { get; }

    /// <summary>
    /// Gets the participant side whose turn is active next, or <c>null</c> if the match has finished.
    /// </summary>
    public BoardSide? NextAttacker { get; }

    /// <summary>
    /// Gets the active round number after the transition.
    /// </summary>
    public int CurrentRound { get; }

    /// <summary>
    /// Gets the multi-attack outcome of a triggered ship special ability (e.g. quadrant ship sunk), if any.
    /// </summary>
    public MultiAttackOutcome? SpecialAbilityOutcome { get; }

    /// <summary>
    /// Initializes a new <see cref="TurnTransitionResult"/> instance.
    /// </summary>
    public TurnTransitionResult(
        BoardSide attacker,
        AttackOutcome outcome,
        bool grantsExtraTurn,
        bool roundAdvanced,
        bool isMatchFinished,
        BoardSide? nextAttacker,
        int currentRound,
        MultiAttackOutcome? specialAbilityOutcome = null)
    {
        ArgumentNullException.ThrowIfNull(outcome);

        Attacker = attacker;
        Outcome = outcome;
        GrantsExtraTurn = grantsExtraTurn;
        RoundAdvanced = roundAdvanced;
        IsMatchFinished = isMatchFinished;
        NextAttacker = nextAttacker;
        CurrentRound = currentRound;
        SpecialAbilityOutcome = specialAbilityOutcome;
    }
}
