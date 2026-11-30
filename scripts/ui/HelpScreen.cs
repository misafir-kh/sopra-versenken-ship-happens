using System;
using Godot;

namespace SopraVersenken.UI;

/// <summary>
/// Overlay screen displaying the game rules, controls, and special mechanics.
/// </summary>
public partial class HelpScreen : Control
{
    private RichTextLabel? _rulesText;
    private Button? _closeButton;

    /// <summary>
    /// Raised when the player closes the help overlay.
    /// </summary>
    public event Action? Closed;

    public override void _Ready()
    {
        _rulesText = GetNode<RichTextLabel>("CenterPanel/MarginContainer/VBoxContainer/RulesScroll/RulesText");
        _closeButton = GetNode<Button>("CenterPanel/MarginContainer/VBoxContainer/CloseButton");

        _closeButton.Pressed += OnClosePressed;
        DisplayGameRules();
    }

    /// <summary>
    /// Populates the help view with the complete game rules and flow.
    /// </summary>
    public void DisplayGameRules()
    {
        if (_rulesText == null)
        {
            return;
        }

        _rulesText.Text =
            "[b]1. Objective[/b]\n" +
            "Sink the entire enemy AI fleet hidden behind the fog before the AI sinks all of your ships.\n\n" +
            "[b]2. The Game Board[/b]\n" +
            "The rectangular grid is divided into two equal halves: your visible bottom half and the enemy's fog-covered top half.\n\n" +
            "[b]3. Phase 1 – Placement Phase[/b]\n" +
            "Place all ships from your fleet horizontally or vertically inside your own board half without overlapping. " +
            "You can rotate ships by 90° and reposition them until you confirm your setup.\n\n" +
            "[b]4. Phase 2 – Attack Phase & Bonus Turns[/b]\n" +
            "A random party starts the attack phase. Select a tile on the enemy half to attack:\n" +
            "• [b]Hit:[/b] You immediately get another attack in the same turn.\n" +
            "• [b]Miss (Water):[/b] Your turn ends and the AI attacks.\n\n" +
            "[b]5. Lightning Events[/b]\n" +
            "Starting from the configured round, the server checks for lightning events at the beginning of each round for both sides. " +
            "A lightning strike hits its target tile and up to 4 orthogonally adjacent tiles (already attacked tiles can be struck again, and no bonus turn is granted).\n\n" +
            "[b]6. Special Ship – Quadrant Ship (2×2)[/b]\n" +
            "The Quadrant Ship occupies a 2×2 square. When completely sunk, it automatically strikes up to 4 diagonally adjacent corner tiles on the enemy board.\n\n" +
            "[b]7. Saving & Controls[/b]\n" +
            "You can save your progress into one of 3 save slots at any time or open this Help page from any screen without losing game progress.";
    }

    private void OnClosePressed()
    {
        Closed?.Invoke();
        QueueFree();
    }
}
