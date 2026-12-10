using System;

namespace SopraVersenken.Model;

/// <summary>
/// Represents an automated or special-ability attack on a single tile that is permitted
/// to strike tiles which have already been attacked previously.
/// </summary>
public abstract class SpecialEffectAttack : Attack
{
    /// <summary>
    /// Gets a value indicating whether <see cref="Attack.TargetTile"/> had already been attacked before this strike.
    /// </summary>
    public bool WasAlreadyAttacked { get; private set; }

    /// <summary>
    /// Initializes a new special-effect attack against the given tile.
    /// </summary>
    /// <param name="targetTile">The board tile targeted by the special effect.</param>
    protected SpecialEffectAttack(Tile targetTile)
        : base(targetTile)
    {
    }

    /// <summary>
    /// Executes the special-effect attack on <see cref="Attack.TargetTile"/> without rejecting
    /// previously attacked tiles.
    /// </summary>
    /// <returns><c>true</c> if a ship occupies <see cref="Attack.TargetTile"/>; otherwise <c>false</c>.</returns>
    /// <exception cref="InvalidOperationException">Thrown when this attack instance has already been executed.</exception>
    public override bool Execute()
    {
        if (IsExecuted)
        {
            throw new InvalidOperationException("This special-effect attack has already been executed.");
        }

        WasAlreadyAttacked = TargetTile.IsAttacked;
        IsHit = TargetTile.ReceiveAttack();
        IsExecuted = true;
        return IsHit;
    }
}
