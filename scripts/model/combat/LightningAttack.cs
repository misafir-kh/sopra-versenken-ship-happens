namespace SopraVersenken.Model;

/// <summary>
/// Represents a single tile strike caused by a server-triggered lightning event.
/// </summary>
public class LightningAttack : SpecialEffectAttack
{
    /// <summary>
    /// Gets a value indicating whether this tile was the primary center coordinate returned by the server
    /// rather than one of its orthogonal neighbor tiles.
    /// </summary>
    public bool IsCenterTile { get; }

    /// <summary>
    /// Initializes a new lightning attack against <paramref name="targetTile"/>.
    /// </summary>
    /// <param name="targetTile">The struck tile.</param>
    /// <param name="isCenterTile"><c>true</c> if this is the central target tile; otherwise <c>false</c>.</param>
    public LightningAttack(Tile targetTile, bool isCenterTile = false)
        : base(targetTile)
    {
        IsCenterTile = isCenterTile;
    }
}
