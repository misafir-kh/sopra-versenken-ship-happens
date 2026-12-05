using System;

namespace SopraVersenken.Model;

/// <summary>
/// Represents an abstract attack targeting a single tile on the game board.
/// </summary>
public abstract class Attack
{
    /// <summary>
    /// Gets the tile targeted by this attack.
    /// </summary>
    public Tile TargetTile { get; }

    /// <summary>
    /// Gets a value indicating whether this attack struck a ship tile.
    /// </summary>
    public bool IsHit { get; protected set; }

    /// <summary>
    /// Gets a value indicating whether <see cref="Execute"/> has already been invoked.
    /// </summary>
    public bool IsExecuted { get; protected set; }

    /// <summary>
    /// Initializes a new attack against the specified target tile.
    /// </summary>
    /// <param name="targetTile">The board tile targeted by this attack.</param>
    protected Attack(Tile targetTile)
    {
        ArgumentNullException.ThrowIfNull(targetTile);
        TargetTile = targetTile;
    }

    /// <summary>
    /// Executes the attack on <see cref="TargetTile"/> and returns whether a ship was hit.
    /// </summary>
    /// <returns><c>true</c> if a ship tile was hit; otherwise <c>false</c>.</returns>
    public abstract bool Execute();
}
