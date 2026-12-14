using System;

namespace SopraVersenken.Model;

/// <summary>
/// Represents the evaluated outcome of an executed attack on a single board tile.
/// </summary>
public class AttackOutcome
{
    /// <summary>
    /// Gets the executed attack instance.
    /// </summary>
    public Attack Attack { get; }

    /// <summary>
    /// Gets the tile targeted by the attack.
    /// </summary>
    public Tile TargetTile { get; }

    /// <summary>
    /// Gets a value indicating whether the attack hit a ship tile.
    /// </summary>
    public bool IsHit { get; }

    /// <summary>
    /// Gets a value indicating whether the attack missed and struck empty water.
    /// </summary>
    public bool IsMiss => !IsHit;

    /// <summary>
    /// Gets the ship occupying <see cref="TargetTile"/> if the attack was a hit; otherwise <c>null</c>.
    /// </summary>
    public Ship? HitShip { get; }

    /// <summary>
    /// Gets a value indicating whether the hit ship is completely sunk after this attack.
    /// </summary>
    public bool IsShipSunk { get; }

    /// <summary>
    /// Gets a value indicating whether this specific attack caused <see cref="HitShip"/> to transition from afloat to sunk.
    /// </summary>
    public bool IsNewlySunk { get; }

    /// <summary>
    /// Initializes a new <see cref="AttackOutcome"/> describing the result of an attack.
    /// </summary>
    /// <param name="attack">The executed attack.</param>
    /// <param name="targetTile">The targeted board tile.</param>
    /// <param name="isHit"><c>true</c> if a ship tile was struck; otherwise <c>false</c>.</param>
    /// <param name="hitShip">The struck ship, or <c>null</c> on a miss.</param>
    /// <param name="isShipSunk"><c>true</c> if the struck ship has all of its tiles hit.</param>
    /// <param name="isNewlySunk"><c>true</c> if this attack sank the ship for the first time.</param>
    public AttackOutcome(
        Attack attack,
        Tile targetTile,
        bool isHit,
        Ship? hitShip = null,
        bool isShipSunk = false,
        bool isNewlySunk = false)
    {
        ArgumentNullException.ThrowIfNull(attack);
        ArgumentNullException.ThrowIfNull(targetTile);

        Attack = attack;
        TargetTile = targetTile;
        IsHit = isHit;
        HitShip = hitShip;
        IsShipSunk = isShipSunk;
        IsNewlySunk = isNewlySunk;
    }
}
