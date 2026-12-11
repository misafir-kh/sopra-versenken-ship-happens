using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SopraVersenken.Model;
using Orientation = SopraVersenken.Model.Orientation;

namespace SopraVersenken.UI;

/// <summary>
/// Displays the fleet overview in the gamescreen HUD for both game phases:
/// unplaced ships and placement controls during the placement phase, and remaining vs. sunk
/// enemy ships during the attack phase.
/// </summary>
public partial class FleetOverview : PanelContainer
{
    private const string FontPath = "res://assets/fonts/Freckle_Face/FreckleFace-Regular.ttf";

    private const string Ship1x1TexturePath = "res://assets/textures/ships/ship_1x1.png";
    private const string Ship1x1SunkTexturePath = "res://assets/textures/ships/ship_1x1_sunk.png";
    private const string Ship2x1TexturePath = "res://assets/textures/ships/ship_2x1.png";
    private const string Ship2x1SunkTexturePath = "res://assets/textures/ships/ship_2x1_sunk.png";
    private const string Ship3x1TexturePath = "res://assets/textures/ships/ship_3x1.png";
    private const string Ship3x1SunkTexturePath = "res://assets/textures/ships/ship_3x1_sunk.png";
    private const string ShipQuadrantTexturePath = "res://assets/textures/ships/ship_quadrant.png";
    private const string ShipQuadrantSunkTexturePath = "res://assets/textures/ships/ship_quadrant_sunk.png";

    private const float TilePreviewSize = 30f;

    private Label? _titleLabel;
    private Label? _subtitleLabel;
    private VBoxContainer? _shipsContainer;
    private HBoxContainer? _placementButtonsRow;
    private Button? _rotateButton;
    private Button? _randomizeButton;
    private Button? _resetButton;
    private Button? _confirmButton;
    private FontFile? _font;
    private Ship? _selectedShip;

    /// <summary>
    /// Raised when the player clicks an unplaced ship entry in the placement phase overview.
    /// </summary>
    public event Action<Ship>? ShipSelected;

    /// <summary>
    /// Raised when the player clicks the Rotate 90° button.
    /// </summary>
    public event Action? RotateRequested;

    /// <summary>
    /// Raised when the player clicks the Randomize Fleet button.
    /// </summary>
    public event Action? RandomizeRequested;

    /// <summary>
    /// Raised when the player clicks the Reset button to clear all placed ships.
    /// </summary>
    public event Action? ResetRequested;

    /// <summary>
    /// Raised when the player clicks the Confirm Placement button to finalize their fleet.
    /// </summary>
    public event Action? ConfirmRequested;

    /// <summary>
    /// Resolves or creates the required child UI nodes and applies consistent HUD styling.
    /// </summary>
    public override void _Ready()
    {
        _font = GD.Load<FontFile>(FontPath);

        StyleBoxEmpty emptyStyle = new();
        AddThemeStyleboxOverride("panel", emptyStyle);
        CustomMinimumSize = new Vector2(400f, 0f);

        VBoxContainer? listRoot = FindChild("OverviewList", recursive: true, owned: false) as VBoxContainer;
        if (listRoot == null)
        {
            listRoot = new VBoxContainer { Name = "OverviewList" };
            AddChild(listRoot);
        }
        listRoot.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        listRoot.SizeFlagsVertical = SizeFlags.ExpandFill;
        listRoot.AddThemeConstantOverride("separation", 6);

        _titleLabel = FindChild("TitleLabel", recursive: true, owned: false) as Label;
        if (_titleLabel == null)
        {
            _titleLabel = new Label { Name = "TitleLabel" };
            listRoot.AddChild(_titleLabel);
        }
        _titleLabel.Text = "Fleet Overview";
        StyleLabel(_titleLabel, 28, new Color(0.96f, 0.82f, 0.38f));

        _subtitleLabel = FindChild("ModeSubtitleLabel", recursive: true, owned: false) as Label;
        if (_subtitleLabel == null)
        {
            _subtitleLabel = new Label { Name = "ModeSubtitleLabel" };
            listRoot.AddChild(_subtitleLabel);
        }
        StyleLabel(_subtitleLabel, 20, new Color(1.0f, 0.86f, 0.45f));

        _shipsContainer = FindChild("ShipsContainer", recursive: true, owned: false) as VBoxContainer;
        if (_shipsContainer == null)
        {
            _shipsContainer = new VBoxContainer { Name = "ShipsContainer" };
            listRoot.AddChild(_shipsContainer);
        }
        _shipsContainer.SizeFlagsHorizontal = SizeFlags.ExpandFill;
        _shipsContainer.AddThemeConstantOverride("separation", 6);

        ScrollContainer shipsScroll = new()
        {
            Name = "ShipsScrollContainer",
            SizeFlagsHorizontal = SizeFlags.ExpandFill,
            SizeFlagsVertical = SizeFlags.ExpandFill,
            HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled
        };

        if (_shipsContainer.GetParent() == listRoot)
        {
            int insertIndex = _shipsContainer.GetIndex();
            listRoot.RemoveChild(_shipsContainer);
            listRoot.AddChild(shipsScroll);
            listRoot.MoveChild(shipsScroll, insertIndex);
        }
        else
        {
            listRoot.AddChild(shipsScroll);
        }

        shipsScroll.AddChild(_shipsContainer);

        CreatePlacementControls(listRoot);
    }

    private void CreatePlacementControls(VBoxContainer listRoot)
    {
        _placementButtonsRow = new HBoxContainer { Name = "PlacementControls" };
        _placementButtonsRow.AddThemeConstantOverride("separation", 10);
        listRoot.AddChild(_placementButtonsRow);

        _rotateButton = CreateActionButton("Rotate 90°");
        _rotateButton.Pressed += () => RotateRequested?.Invoke();
        _placementButtonsRow.AddChild(_rotateButton);

        _randomizeButton = CreateActionButton("Randomize");
        _randomizeButton.Pressed += () => RandomizeRequested?.Invoke();
        _placementButtonsRow.AddChild(_randomizeButton);

        _resetButton = CreateActionButton("Reset");
        _resetButton.Pressed += () => ResetRequested?.Invoke();
        _placementButtonsRow.AddChild(_resetButton);

        _confirmButton = CreateActionButton("Confirm Placement");
        _confirmButton.CustomMinimumSize = new Vector2(0f, 42f);
        _confirmButton.Disabled = true;
        _confirmButton.Pressed += () => ConfirmRequested?.Invoke();
        listRoot.AddChild(_confirmButton);
    }

    private Button CreateActionButton(string text)
    {
        Button button = new()
        {
            Text = text,
            CustomMinimumSize = new Vector2(120f, 40f),
            SizeFlagsHorizontal = SizeFlags.ExpandFill
        };

        if (_font != null)
        {
            button.AddThemeFontOverride("font", _font);
        }

        button.AddThemeFontSizeOverride("font_size", 20);
        button.AddThemeColorOverride("font_color", Colors.White);

        StyleBoxFlat normalStyle = new()
        {
            BgColor = new Color(0.11f, 0.27f, 0.44f, 0.92f),
            BorderColor = new Color(0.92f, 0.76f, 0.34f, 0.90f),
            BorderWidthLeft = 2,
            BorderWidthTop = 2,
            BorderWidthRight = 2,
            BorderWidthBottom = 2,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6
        };
        button.AddThemeStyleboxOverride("normal", normalStyle);

        StyleBoxFlat hoverStyle = (StyleBoxFlat)normalStyle.Duplicate();
        hoverStyle.BgColor = new Color(0.17f, 0.38f, 0.58f, 0.98f);
        button.AddThemeStyleboxOverride("hover", hoverStyle);

        return button;
    }

    /// <summary>
    /// Sets the currently selected ship and refreshes the placement view.
    /// </summary>
    public void SetSelectedShip(Ship? selectedShip, Fleet? playerFleet = null)
    {
        _selectedShip = selectedShip;
        if (playerFleet != null)
        {
            ShowPlacementPhase(playerFleet);
        }
    }

    /// <summary>
    /// Displays all remaining unplaced ships of the player during the placement phase.
    /// </summary>
    public void ShowPlacementPhase(Fleet playerFleet, bool isConfirmed = false)
    {
        ArgumentNullException.ThrowIfNull(playerFleet);

        if (_placementButtonsRow != null)
        {
            _placementButtonsRow.Visible = true;
        }

        if (_confirmButton != null)
        {
            _confirmButton.Visible = true;
            _confirmButton.Disabled = isConfirmed || !playerFleet.AllShipsPlaced;
        }

        if (_rotateButton != null)
        {
            _rotateButton.Disabled = isConfirmed;
        }

        if (_randomizeButton != null)
        {
            _randomizeButton.Disabled = isConfirmed;
        }

        if (_subtitleLabel != null)
        {
            _subtitleLabel.Text = "Ships to Place";
            _subtitleLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.86f, 0.45f));
        }

        ClearEntries();

        List<Ship> unplaced = playerFleet.Ships.Where(s => !s.IsPlaced).ToList();

        if (_resetButton != null)
        {
            _resetButton.Disabled = isConfirmed || !playerFleet.Ships.Any(s => s.IsPlaced);
        }

        if (unplaced.Count == 0)
        {
            string statusText = isConfirmed
                ? "Placement confirmed! Ready for battle."
                : "All ships placed! Click Confirm Placement.";
            _shipsContainer?.AddChild(CreateLabel(statusText, 21, new Color(0.55f, 0.95f, 0.65f)));
            return;
        }

        foreach (IGrouping<string, Ship> group in unplaced.GroupBy(s => s.Type.Name))
        {
            Ship candidate = (_selectedShip != null && group.Contains(_selectedShip))
                ? _selectedShip
                : group.First();
            bool isSelected = ReferenceEquals(_selectedShip, candidate);

            AddShipGroupRow(group.First().Type, group.Count(), sunkCount: 0, candidate, isSelected);
        }
    }

    /// <summary>
    /// Displays the remaining unsunk ships for both parties during the attack phase.
    /// </summary>
    public void ShowAttackPhase(Fleet playerFleet, Fleet opponentFleet)
    {
        ArgumentNullException.ThrowIfNull(playerFleet);
        ArgumentNullException.ThrowIfNull(opponentFleet);

        if (_placementButtonsRow != null)
        {
            _placementButtonsRow.Visible = false;
        }

        if (_confirmButton != null)
        {
            _confirmButton.Visible = false;
        }

        if (_subtitleLabel != null)
        {
            _subtitleLabel.Text = "Ships Left to Sink";
            _subtitleLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.52f, 0.45f));
        }

        ClearEntries();

        _shipsContainer?.AddChild(CreateLabel("Enemy Fleet (Your Targets):", 18, new Color(1.0f, 0.75f, 0.45f)));
        AddFleetGroups(opponentFleet);

        MarginContainer spacer = new();
        spacer.AddThemeConstantOverride("margin_top", 4);
        spacer.AddChild(CreateLabel("Your Fleet (AI Targets):", 18, new Color(0.60f, 0.88f, 1.0f)));
        _shipsContainer?.AddChild(spacer);

        AddFleetGroups(playerFleet);
    }

    private void AddFleetGroups(Fleet fleet)
    {
        foreach (IGrouping<string, Ship> group in fleet.Ships.GroupBy(s => s.Type.Name))
        {
            int total = group.Count();
            int sunk = group.Count(s => s.IsSunk());
            int remaining = total - sunk;
            AddShipGroupRow(group.First().Type, remaining, sunk);
        }
    }

    private void AddShipGroupRow(
        ShipType type,
        int remainingCount,
        int sunkCount,
        Ship? selectableShip = null,
        bool isSelected = false)
    {
        if (_shipsContainer == null)
        {
            return;
        }

        bool allSunk = remainingCount == 0;
        string sizeLabel = type.IsQuadrant ? "2x2" : $"{type.Length}x1";
        string statusText = sunkCount > 0 ? $" ({sunkCount} sunk)" : string.Empty;

        PanelContainer card = new()
        {
            MouseFilter = selectableShip != null ? MouseFilterEnum.Stop : MouseFilterEnum.Ignore
        };

        StyleBoxFlat cardStyle = new()
        {
            BgColor = isSelected
                ? new Color(0.14f, 0.32f, 0.48f, 0.75f)
                : new Color(0.06f, 0.14f, 0.24f, selectableShip != null ? 0.35f : 0f),
            BorderColor = isSelected
                ? new Color(0.45f, 0.95f, 0.62f, 0.95f)
                : new Color(0.90f, 0.75f, 0.35f, selectableShip != null ? 0.45f : 0f),
            BorderWidthLeft = selectableShip != null ? 2 : 0,
            BorderWidthTop = selectableShip != null ? 2 : 0,
            BorderWidthRight = selectableShip != null ? 2 : 0,
            BorderWidthBottom = selectableShip != null ? 2 : 0,
            CornerRadiusTopLeft = 6,
            CornerRadiusTopRight = 6,
            CornerRadiusBottomLeft = 6,
            CornerRadiusBottomRight = 6,
            ContentMarginLeft = selectableShip != null ? 8 : 0,
            ContentMarginTop = selectableShip != null ? 4 : 0,
            ContentMarginRight = selectableShip != null ? 8 : 0,
            ContentMarginBottom = selectableShip != null ? 4 : 0
        };
        card.AddThemeStyleboxOverride("panel", cardStyle);

        if (selectableShip != null)
        {
            Ship capturedShip = selectableShip;
            card.GuiInput += (@event) =>
            {
                if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
                {
                    ShipSelected?.Invoke(capturedShip);
                }
            };
        }

        VBoxContainer row = new() { MouseFilter = MouseFilterEnum.Ignore };
        row.AddThemeConstantOverride("separation", 2);

        Color textColor = allSunk ? new Color(0.68f, 0.72f, 0.76f) : Colors.White;
        row.AddChild(CreateLabel($"{remainingCount}x {type.Name} ({sizeLabel}){statusText}", 17, textColor));

        int cols = type.IsQuadrant ? 2 : type.Length;
        int rows = type.IsQuadrant ? 2 : 1;
        float width = cols * TilePreviewSize;
        float height = rows * TilePreviewSize;

        Control holder = new()
        {
            CustomMinimumSize = new Vector2(width, height),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin,
            MouseFilter = MouseFilterEnum.Ignore
        };

        TextureRect icon = new()
        {
            Texture = LoadShipTexture(type, allSunk),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale,
            MouseFilter = MouseFilterEnum.Ignore
        };

        if (type.IsQuadrant && isSelected && selectableShip != null)
        {
            icon.Size = new Vector2(width, height);
            icon.PivotOffset = new Vector2(width / 2f, height / 2f);
            icon.Position = Vector2.Zero;
            icon.RotationDegrees = selectableShip.Orientation == Orientation.Vertical ? 90f : 0f;
        }
        else if (!type.IsQuadrant && type.Length > 1)
        {
            icon.Size = new Vector2(height, width);
            icon.PivotOffset = new Vector2(height / 2f, width / 2f);
            icon.Position = new Vector2((width - height) / 2f, (height - width) / 2f);
            icon.RotationDegrees = 90f;
        }
        else
        {
            icon.SetAnchorsPreset(LayoutPreset.FullRect);
        }

        holder.AddChild(icon);
        row.AddChild(holder);
        card.AddChild(row);
        _shipsContainer.AddChild(card);
    }

    private static Texture2D? LoadShipTexture(ShipType type, bool isSunk)
    {
        string path;
        if (type.IsQuadrant)
        {
            path = isSunk ? ShipQuadrantSunkTexturePath : ShipQuadrantTexturePath;
        }
        else if (type.Length == 1)
        {
            path = isSunk ? Ship1x1SunkTexturePath : Ship1x1TexturePath;
        }
        else if (type.Length == 2)
        {
            path = isSunk ? Ship2x1SunkTexturePath : Ship2x1TexturePath;
        }
        else
        {
            path = isSunk ? Ship3x1SunkTexturePath : Ship3x1TexturePath;
        }

        return GD.Load<Texture2D>(path);
    }

    private Label CreateLabel(string text, int size, Color color)
    {
        Label label = new()
        {
            Text = text,
            MouseFilter = MouseFilterEnum.Ignore
        };
        StyleLabel(label, size, color);
        return label;
    }

    private void StyleLabel(Label label, int size, Color color)
    {
        if (_font != null)
        {
            label.AddThemeFontOverride("font", _font);
        }

        label.AddThemeFontSizeOverride("font_size", size);
        label.AddThemeColorOverride("font_color", color);
        label.AddThemeConstantOverride("outline_size", 4);
        label.AddThemeColorOverride("font_outline_color", Colors.Black);
    }

    private void ClearEntries()
    {
        if (_shipsContainer == null)
        {
            return;
        }

        foreach (Node child in _shipsContainer.GetChildren())
        {
            _shipsContainer.RemoveChild(child);
            child.QueueFree();
        }
    }
}
