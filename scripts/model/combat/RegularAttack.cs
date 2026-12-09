using System;

namespace SopraVersenken.Model;

/// <summary>
/// Represents a standard player or AI attack on a previously unattacked tile.
/// </summary>
public class RegularAttack : Attack
{
    /// <summary>
    /// Initializes a new regular attack against an unattacked tile.
    /// </summary>
    /// <param name="targetTile">The tile to attack.</param>
    public RegularAttack(Tile targetTile)
        : base(targetTile)
    {
    }

    /// <summary>
    /// Validates that the target tile has not been attacked yet and executes the attack.
    /// </summary>
    /// <returns><c>true</c> if a ship tile was hit; otherwise <c>false</c>.</returns>
    /// <exception cref="InvalidOperationException">
    /// Thrown when the attack was already executed or the target tile has already been attacked.
    /// </exception>
    public override bool Execute()
    {
        if (IsExecuted)
        {
            throw new InvalidOperationException("This regular attack has already been executed.");
        }

        // Regular attacks may only target tiles that have not been attacked yet
        if (TargetTile.IsAttacked)
        {
            throw new InvalidOperationException(
                $"Tile ({TargetTile.X}, {TargetTile.Y}) has already been attacked.");
        }

        IsHit = TargetTile.ReceiveAttack();
        IsExecuted = true;
        return IsHit;
    }
}
