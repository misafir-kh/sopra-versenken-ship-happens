using System;
using System.Collections.Generic;
using System.Linq;

namespace SopraVersenken.Model;

/// <summary>
/// Summarizes the evaluated tile outcomes of a multi-tile area attack such as a lightning strike
/// or a ship special ability.
/// </summary>
public class MultiAttackOutcome
{
    /// <summary>
    /// Gets the board half whose tiles were struck by this multi-attack.
    /// </summary>
    public BoardSide TargetSide { get; }

    /// <summary>
    /// Gets the individual <see cref="AttackOutcome"/> for every affected tile.
    /// </summary>
    public IReadOnlyList<AttackOutcome> TileOutcomes { get; }

    /// <summary>
    /// Gets the total number of board tiles affected by this multi-attack.
    /// </summary>
    public int AffectedTileCount => TileOutcomes.Count;

    /// <summary>
    /// Gets the number of affected tiles occupied by a ship (including previously hit ship tiles).
    /// </summary>
    public int HitCount { get; }

    /// <summary>
    /// Gets the number of undamaged ship tiles (<see cref="TileState.Occupied"/>) damaged for the first time.
    /// </summary>
    public int NewlyDamagedTileCount { get; }

    /// <summary>
    /// Gets the distinct ships that transitioned from afloat to completely sunk during this multi-attack.
    /// </summary>
    public IReadOnlyList<Ship> SunkShips { get; }

    /// <summary>
    /// Gets a value indicating whether at least one affected tile contained a ship.
    /// </summary>
    public bool AnyHit => HitCount > 0;

    /// <summary>
    /// Gets a value indicating whether at least one previously undamaged ship tile was hit.
    /// </summary>
    public bool AnyNewShipDamage => NewlyDamagedTileCount > 0;

    /// <summary>
    /// Gets a value indicating whether at least one ship was newly sunk by this multi-attack.
    /// </summary>
    public bool AnyShipSunk => SunkShips.Count > 0;

    /// <summary>
    /// Gets a value indicating whether all ships on <see cref="TargetSide"/> are now completely sunk.
    /// </summary>
    public bool IsDefenderFleetDefeated { get; }

    /// <summary>
    /// Initializes a new <see cref="MultiAttackOutcome"/> from individual evaluated tile outcomes.
    /// </summary>
    /// <param name="targetSide">The board half targeted by the multi-attack.</param>
    /// <param name="tileOutcomes">The evaluated per-tile outcomes.</param>
    /// <param name="newlyDamagedTileCount">The count of tiles that were undamaged ship tiles prior to the attack.</param>
    /// <param name="isDefenderFleetDefeated"><c>true</c> if the targeted fleet has no remaining afloat ships.</param>
    public MultiAttackOutcome(
        BoardSide targetSide,
        IEnumerable<AttackOutcome> tileOutcomes,
        int newlyDamagedTileCount,
        bool isDefenderFleetDefeated)
    {
        ArgumentNullException.ThrowIfNull(tileOutcomes);

        TargetSide = targetSide;
        List<AttackOutcome> outcomesList = tileOutcomes.ToList();
        TileOutcomes = outcomesList.AsReadOnly();
        HitCount = outcomesList.Count(outcome => outcome.IsHit);
        NewlyDamagedTileCount = Math.Max(0, newlyDamagedTileCount);
        SunkShips = outcomesList
            .Where(outcome => outcome.IsNewlySunk && outcome.HitShip != null)
            .Select(outcome => outcome.HitShip!)
            .Distinct()
            .ToList()
            .AsReadOnly();
        IsDefenderFleetDefeated = isDefenderFleetDefeated;
    }
}
