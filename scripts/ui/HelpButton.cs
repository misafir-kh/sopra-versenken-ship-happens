using Godot;

namespace SopraVersenken.UI;

/// <summary>
/// Button script that opens the help screen as a full-screen overlay without resetting the active scene.
/// </summary>
public partial class HelpButton : Button
{
    private const string HelpScenePath = "res://scenes/HelpScreen.tscn";
    private CanvasLayer? _overlayLayer;

    public override void _Ready()
    {
        Pressed += OnHelpPressed;
    }

    private void OnHelpPressed()
    {
        if (_overlayLayer != null && IsInstanceValid(_overlayLayer))
        {
            return;
        }

        PackedScene? helpScene = GD.Load<PackedScene>(HelpScenePath);
        if (helpScene == null)
        {
            GD.PushError($"Failed to load help scene at '{HelpScenePath}'.");
            return;
        }

        HelpScreen helpScreen = helpScene.Instantiate<HelpScreen>();

        // Wrap in a CanvasLayer so full-rect Control anchors expand properly above Node2D scenes
        CanvasLayer overlayLayer = new()
        {
            Layer = 10
        };

        overlayLayer.AddChild(helpScreen);
        GetTree().CurrentScene.AddChild(overlayLayer);
        _overlayLayer = overlayLayer;

        helpScreen.Closed += () =>
        {
            if (IsInstanceValid(overlayLayer))
            {
                overlayLayer.QueueFree();
            }

            _overlayLayer = null;
        };
    }
}
