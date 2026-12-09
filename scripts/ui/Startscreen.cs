using System;
using Godot;

namespace SopraVersenken.UI;

/// <summary>
/// Controls the start screen menu and opens the reusable <see cref="SaveSlotsMenu"/> overlay.
/// </summary>
public partial class Startscreen : Node2D
{
    private const string SaveSlotsScenePath = "res://scenes/SaveSlotsMenu.tscn";

    private Button? _loadButton;
    private CanvasLayer? _saveSlotsLayer;
    private SaveSlotsMenu? _activeSaveSlotsMenu;

    /// <summary>
    /// Raised when the player requests loading a specific 1-based save slot (1..3).
    /// </summary>
    public event Action<int>? LoadSlotRequested;

    /// <summary>
    /// Raised when the player requests deleting a specific 1-based save slot (1..3).
    /// </summary>
    public event Action<int>? DeleteSlotRequested;

    /// <summary>
    /// Gets the currently open <see cref="SaveSlotsMenu"/> instance, or <c>null</c> when closed.
    /// </summary>
    public SaveSlotsMenu? ActiveSaveSlotsMenu => _activeSaveSlotsMenu;

    /// <summary>
    /// Gets a value indicating whether the save slot overview is currently visible.
    /// </summary>
    public bool IsSaveSlotsVisible => _saveSlotsLayer != null && IsInstanceValid(_saveSlotsLayer);

    /// <summary>
    /// Connects the start screen Load button to open the save slot overview.
    /// </summary>
    public override void _Ready()
    {
        _loadButton = FindChild("ButtonLoad", recursive: true, owned: false) as Button;
        if (_loadButton != null)
        {
            _loadButton.Pressed += ShowSaveSlots;
        }
    }

    /// <summary>
    /// Instantiates and displays <c>SaveSlotsMenu.tscn</c> inside a <see cref="CanvasLayer"/> overlay.
    /// </summary>
    public void ShowSaveSlots()
    {
        if (IsSaveSlotsVisible)
        {
            _activeSaveSlotsMenu?.RefreshSlots();
            return;
        }

        PackedScene? saveSlotsScene = GD.Load<PackedScene>(SaveSlotsScenePath);
        if (saveSlotsScene == null)
        {
            GD.PushError($"Failed to load save slots scene at '{SaveSlotsScenePath}'.");
            return;
        }

        SaveSlotsMenu menu = saveSlotsScene.Instantiate<SaveSlotsMenu>();
        menu.LoadSlotRequested += slotNumber => LoadSlotRequested?.Invoke(slotNumber);
        menu.DeleteSlotRequested += slotNumber => DeleteSlotRequested?.Invoke(slotNumber);

        // Wrap in a CanvasLayer (below HelpScreen's Layer = 10) so Control anchors expand over Node2D
        CanvasLayer overlayLayer = new()
        {
            Name = "SaveSlotsOverlayLayer",
            Layer = 5
        };

        overlayLayer.AddChild(menu);
        AddChild(overlayLayer);

        _saveSlotsLayer = overlayLayer;
        _activeSaveSlotsMenu = menu;

        menu.Closed += HideSaveSlots;
    }

    /// <summary>
    /// Closes the save slot overview overlay and returns to the start screen main menu.
    /// </summary>
    public void HideSaveSlots()
    {
        if (_saveSlotsLayer != null && IsInstanceValid(_saveSlotsLayer))
        {
            _saveSlotsLayer.QueueFree();
        }

        _saveSlotsLayer = null;
        _activeSaveSlotsMenu = null;
    }
}
