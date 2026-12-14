namespace SopraVersenken.Model;

/// <summary>
/// Represents a single tile strike caused by a ship's special ability (such as a diagonal corner salvo).
/// </summary>
public class AbilityAreaAttack : SpecialEffectAttack
{
    /// <summary>
    /// Initializes a new special-ability area attack against <paramref name="targetTile"/>.
    /// </summary>
    /// <param name="targetTile">The struck tile.</param>
    public AbilityAreaAttack(Tile targetTile)
        : base(targetTile)
    {
    }
}
