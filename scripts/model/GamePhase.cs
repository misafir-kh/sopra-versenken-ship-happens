namespace SopraVersenken.Model;

/// <summary>
/// Represents the high-level phases of a match.
/// </summary>
public enum GamePhase
{
    /// <summary>
    /// Both participants are placing their fleets on their respective board halves.
    /// </summary>
    Placement,

    /// <summary>
    /// Both fleets are confirmed and participants take turns attacking enemy tiles.
    /// </summary>
    Attack,

    /// <summary>
    /// One participant's fleet has been completely sunk and the match has ended.
    /// </summary>
    Finished
}
