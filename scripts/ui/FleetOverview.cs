using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SopraVersenken.Config;
using SopraVersenken.Model;

namespace SopraVersenken.UI;

/// <summary>
/// Displays the fleet overview in the gamescreen HUD for both game phases:
/// unplaced ships during the placement phase, and remaining vs. sunk enemy ships
/// during the attack phase.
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

    private const float TilePreviewSize = 44f;

    private Label? _titleLabel;
    private Label? _subtitleLabel;
    private VBoxContainer? _shipsContainer;
    private FontFile? _font;

    /// <summary>
    /// Resolves or creates the required child UI nodes and applies consistent HUD styling.
    /// </summary>
    public override void _Ready()
    {
        _font = GD.Load<FontFile>(FontPath);

        StyleBoxEmpty emptyStyle = new();
        AddThemeStyleboxOverride("panel", emptyStyle);
        CustomMinimumSize = new Vector2(360f, 0f);

        VBoxContainer? listRoot = FindChild("OverviewList", recursive: true, owned: false) as VBoxContainer;
        if (listRoot == null)
        {
            listRoot = new VBoxContainer { Name = "OverviewList" };
            AddChild(listRoot);
        }
        listRoot.AddThemeConstantOverride("separation", 8);

        _titleLabel = FindChild("TitleLabel", recursive: true, owned: false) as Label;
        if (_titleLabel == null)
        {
            _titleLabel = new Label { Name = "TitleLabel" };
            listRoot.AddChild(_titleLabel);
        }
        _titleLabel.Text = "Fleet Overview";
        StyleLabel(_titleLabel, 30, new Color(0.96f, 0.82f, 0.38f));

        _subtitleLabel = FindChild("ModeSubtitleLabel", recursive: true, owned: false) as Label;
        if (_subtitleLabel == null)
        {
            _subtitleLabel = new Label { Name = "ModeSubtitleLabel" };
            listRoot.AddChild(_subtitleLabel);
        }
        StyleLabel(_subtitleLabel, 22, new Color(1.0f, 0.86f, 0.45f));

        _shipsContainer = FindChild("ShipsContainer", recursive: true, owned: false) as VBoxContainer;
        if (_shipsContainer == null)
        {
            _shipsContainer = new VBoxContainer { Name = "ShipsContainer" };
            listRoot.AddChild(_shipsContainer);
        }
        _shipsContainer.AddThemeConstantOverride("separation", 12);
    }

    /// <summary>
    /// Displays all configured ships at the start of the placement phase.
    /// </summary>
    /// <param name="config">The loaded game configuration.</param>
    public void ShowPlacementPhase(GameConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        ShowPlacementPhase(Fleet.FromConfig(BoardSide.Player, config));
    }

    /// <summary>
    /// Displays all remaining unplaced ships of the player during the placement phase.
    /// </summary>
    /// <param name="playerFleet">The player's fleet.</param>
    public void ShowPlacementPhase(Fleet playerFleet)
    {
        ArgumentNullException.ThrowIfNull(playerFleet);

        if (_subtitleLabel != null)
        {
            _subtitleLabel.Text = "Ships to Place";
            _subtitleLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.86f, 0.45f));
        }

        ClearEntries();

        List<Ship> unplaced = playerFleet.Ships.Where(s => !s.IsPlaced).ToList();
        if (unplaced.Count == 0)
        {
            _shipsContainer?.AddChild(CreateLabel("All ships placed!", 21, new Color(0.55f, 0.95f, 0.65f)));
            return;
        }

        foreach (IGrouping<string, Ship> group in unplaced.GroupBy(s => s.Type.Name))
        {
            AddShipGroupRow(group.First().Type, group.Count(), sunkCount: 0);
        }
    }

    /// <summary>
    /// Displays the remaining unsunk ships for both parties during the attack phase.
    /// </summary>
    /// <param name="playerFleet">The player's fleet.</param>
    /// <param name="opponentFleet">The AI opponent's fleet.</param>
    public void ShowAttackPhase(Fleet playerFleet, Fleet opponentFleet)
    {
        ArgumentNullException.ThrowIfNull(playerFleet);
        ArgumentNullException.ThrowIfNull(opponentFleet);

        if (_subtitleLabel != null)
        {
            _subtitleLabel.Text = "Ships Left to Sink";
            _subtitleLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.52f, 0.45f));
        }

        ClearEntries();

        _shipsContainer?.AddChild(CreateLabel("Enemy Fleet (Your Targets):", 20, new Color(1.0f, 0.75f, 0.45f)));
        AddFleetGroups(opponentFleet);

        MarginContainer spacer = new();
        spacer.AddThemeConstantOverride("margin_top", 8);
        spacer.AddChild(CreateLabel("Your Fleet (AI Targets):", 20, new Color(0.60f, 0.88f, 1.0f)));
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

    private void AddShipGroupRow(ShipType type, int remainingCount, int sunkCount)
    {
        if (_shipsContainer == null)
        {
            return;
        }

        bool allSunk = remainingCount == 0;
        string sizeLabel = type.IsQuadrant ? "2x2" : $"{type.Length}x1";
        string statusText = sunkCount > 0 ? $" ({sunkCount} sunk)" : string.Empty;

        VBoxContainer row = new();
        row.AddThemeConstantOverride("separation", 4);

        Color textColor = allSunk ? new Color(0.68f, 0.72f, 0.76f) : Colors.White;
        row.AddChild(CreateLabel($"{remainingCount}x {type.Name} ({sizeLabel}){statusText}", 19, textColor));

        int cols = type.IsQuadrant ? 2 : type.Length;
        int rows = type.IsQuadrant ? 2 : 1;
        float width = cols * TilePreviewSize;
        float height = rows * TilePreviewSize;

        Control holder = new()
        {
            CustomMinimumSize = new Vector2(width, height),
            SizeFlagsHorizontal = SizeFlags.ShrinkBegin
        };

        TextureRect icon = new()
        {
            Texture = LoadShipTexture(type, allSunk),
            ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
            StretchMode = TextureRect.StretchModeEnum.Scale
        };

        // Rotate multi-tile linear ship sprites horizontally to match tile proportions
        if (!type.IsQuadrant && type.Length > 1)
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
        _shipsContainer.AddChild(row);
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
        Label label = new() { Text = text };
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
