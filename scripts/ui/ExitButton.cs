using Godot;

namespace SopraVersenken.UI;

/// <summary>
/// Closes the running application cleanly when this button is pressed.
/// </summary>
public partial class ExitButton : Button
{
    /// <summary>
    /// Connects the button's pressed signal to the application exit handler.
    /// </summary>
    public override void _Ready()
    {
        Pressed += ExitGame;
    }

    private void ExitGame()
    {
        GetTree().Quit();
    }
}