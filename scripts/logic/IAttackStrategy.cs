namespace SopraVersenken.Logic;

/// <summary>
/// Strategy interface for selecting the AI's next attack coordinates
/// using only permitted observations in <see cref="AIKnowledge"/>.
/// </summary>
public interface IAttackStrategy
{
    /// <summary>
    /// Calculates the next unattacked target coordinates (<c>X</c>, <c>Y</c>) on the opponent's half.
    /// </summary>
    /// <param name="knowledge">The AI's permitted knowledge base.</param>
    /// <returns>Valid, previously unattacked target coordinates.</returns>
    (int X, int Y) CalculateNextTarget(AIKnowledge knowledge);
}
