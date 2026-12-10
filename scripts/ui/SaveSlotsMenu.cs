using System;
using System.Collections.Generic;
using System.IO;
using Godot;
using SopraVersenken.Persistence;

namespace SopraVersenken.UI;

/// <summary>
/// Defines whether <see cref="SaveSlotsMenu"/> is opened to load/delete or save a match.
/// </summary>
public enum SaveSlotsMenuMode
{
    Load,
    Save
}

/// <summary>
/// Displays the overview of all three save slots including preview thumbnails,
/// occupancy status/summary, overwrite confirmation dialog, and Load/Save, Delete, and Back controls.
/// </summary>
public partial class SaveSlotsMenu : Control
{
    private const string FontPath = "res://assets/fonts/Freckle_Face/FreckleFace-Regular.ttf";

    private readonly SaveManager _saveManager = new();
    private readonly TextureRect?[] _previewTextures = new TextureRect?[SaveManager.SlotCount];
    private readonly Label?[] _previewPlaceholders = new Label?[SaveManager.SlotCount];
    private readonly Label?[] _titleLabels = new Label?[SaveManager.SlotCount];
    private readonly Button?[] _primaryButtons = new Button?[SaveManager.SlotCount];
    private readonly Button?[] _deleteButtons = new Button?[SaveManager.SlotCount];

    private SaveSlotsMenuMode _mode = SaveSlotsMenuMode.Load;
    private int? _pendingOverwriteSlot;
    private bool _isReady;

    private Label? _titleLabel;
    private Label? _subtitleLabel;
    private Label? _feedbackLabel;
    private Button? _backButton;

    private ColorRect? _overwriteBackdrop;
    private Label? _overwriteTitleLabel;
    private Label? _overwriteMessageLabel;
    private Button? _confirmOverwriteButton;
    private Button? _cancelOverwriteButton;

    /// <summary>
    /// Raised when the player selects an empty save slot or confirms overwriting an occupied slot (1..3).
    /// </summary>
    public event Action<int>? SaveSlotRequested;

    /// <summary>
    /// Raised when the player clicks "Load" on an occupied save slot (1..3).
    /// </summary>
    public event Action<int>? LoadSlotRequested;

    /// <summary>
    /// Raised when the player clicks "Delete" on an occupied save slot (1..3).
    /// </summary>
    public event Action<int>? DeleteSlotRequested;

    /// <summary>
    /// Raised when the player closes the save slot overview via Back or Escape.
    /// </summary>
    public event Action? Closed;

    /// <summary>
    /// Gets the <see cref="SaveManager"/> backing the displayed slots.
    /// </summary>
    public SaveManager SaveManager => _saveManager;

    /// <summary>
    /// Gets the 1-based slot number currently awaiting overwrite confirmation, or <c>null</c> when none is pending.
    /// </summary>
    public int? PendingOverwriteSlot => _pendingOverwriteSlot;

    /// <summary>
    /// Gets a value indicating whether the overwrite confirmation dialog is currently visible.
    /// </summary>
    public bool IsOverwriteConfirmationVisible => _overwriteBackdrop != null && _overwriteBackdrop.Visible;

    /// <summary>
    /// Switches the menu into Save mode so players can store the active match in any of the three slots.
    /// </summary>
    public void ConfigureForSave()
    {
        _mode = SaveSlotsMenuMode.Save;
        HideOverwriteConfirmation();

        if (_isReady)
        {
            ApplyModeTexts();
            RefreshSlots();
        }
    }

    /// <summary>
    /// Displays a status or error message in the menu's feedback bar.
    /// </summary>
    public void ShowStatusFeedback(string message, bool isError = false)
    {
        if (_feedbackLabel == null)
        {
            return;
        }

        _feedbackLabel.Text = message;
        _feedbackLabel.AddThemeColorOverride(
            "font_color",
            isError ? new Color(0.96f, 0.36f, 0.36f) : new Color(0.98f, 0.84f, 0.42f));
    }

    /// <summary>
    /// Binds all slot controls, builds the overwrite confirmation modal, connects signals, and refreshes slot states.
    /// </summary>
    public override void _Ready()
    {
        _titleLabel = FindChild("TitleLabel", recursive: true, owned: false) as Label;
        _subtitleLabel = FindChild("SubtitleLabel", recursive: true, owned: false) as Label;
        _feedbackLabel = FindChild("FeedbackLabel", recursive: true, owned: false) as Label;
        _backButton = FindChild("BackButton", recursive: true, owned: false) as Button;
        if (_backButton != null)
        {
            _backButton.Pressed += CloseMenu;
        }

        for (int i = 0; i < SaveManager.SlotCount; i++)
        {
            int slotNumber = i + 1;
            _previewTextures[i] = FindChild($"Slot{slotNumber}PreviewImage", recursive: true, owned: false) as TextureRect;
            _previewPlaceholders[i] = FindChild($"Slot{slotNumber}PreviewPlaceholder", recursive: true, owned: false) as Label;
            _titleLabels[i] = FindChild($"Slot{slotNumber}TitleLabel", recursive: true, owned: false) as Label;

            Button? primaryButton = FindChild($"Slot{slotNumber}LoadButton", recursive: true, owned: false) as Button;
            if (primaryButton != null)
            {
                primaryButton.Pressed += () => OnPrimaryButtonPressed(slotNumber);
                _primaryButtons[i] = primaryButton;
            }

            Button? deleteButton = FindChild($"Slot{slotNumber}DeleteButton", recursive: true, owned: false) as Button;
            if (deleteButton != null)
            {
                deleteButton.Pressed += () => OnDeleteButtonPressed(slotNumber);
                _deleteButtons[i] = deleteButton;
            }
        }

        BuildOverwriteConfirmationDialog();

        _isReady = true;
        ApplyModeTexts();
        RefreshSlots();
    }

    /// <summary>
    /// Cancels a pending overwrite prompt or closes the save slot overview when Escape (<c>ui_cancel</c>) is pressed.
    /// </summary>
    public override void _UnhandledInput(InputEvent @event)
    {
        if (!@event.IsActionPressed("ui_cancel"))
        {
            return;
        }

        if (IsOverwriteConfirmationVisible)
        {
            CancelOverwrite();
        }
        else
        {
            CloseMenu();
        }

        GetViewport().SetInputAsHandled();
    }

    /// <summary>
    /// Updates each slot's label ("Empty" vs. status/summary), preview thumbnail, and button states.
    /// </summary>
    public void RefreshSlots()
    {
        IReadOnlyList<SaveSlot> slots = _saveManager.GetSaveSlots();
        for (int i = 0; i < slots.Count && i < SaveManager.SlotCount; i++)
        {
            SaveSlot slot = slots[i];
            bool occupied = slot.IsOccupied();

            Label? titleLabel = _titleLabels[i];
            if (titleLabel != null)
            {
                if (occupied)
                {
                    string timestamp = slot.LastSavedAt?.ToString("yyyy-MM-dd HH:mm") ?? "Unknown date";
                    titleLabel.Text = string.IsNullOrWhiteSpace(slot.Summary)
                        ? $"Slot {slot.SlotNumber} – Saved: {timestamp}"
                        : $"Slot {slot.SlotNumber} – {slot.Summary} ({timestamp})";
                    titleLabel.AddThemeFontSizeOverride("font_size", 24);
                    titleLabel.AddThemeColorOverride("font_color", new Color(0.98f, 0.84f, 0.28f));
                }
                else
                {
                    titleLabel.Text = "Empty";
                    titleLabel.AddThemeFontSizeOverride("font_size", 38);
                    titleLabel.AddThemeColorOverride("font_color", Colors.White);
                }
            }

            UpdateSlotPreview(i, slot);

            Button? primaryButton = _primaryButtons[i];
            Button? deleteButton = _deleteButtons[i];

            if (_mode == SaveSlotsMenuMode.Save)
            {
                if (primaryButton != null)
                {
                    primaryButton.Text = "Save";
                    primaryButton.Disabled = false;
                }

                if (deleteButton != null)
                {
                    deleteButton.Visible = false;
                }
            }
            else
            {
                if (primaryButton != null)
                {
                    primaryButton.Text = "Load";
                    primaryButton.Disabled = !occupied;
                }

                if (deleteButton != null)
                {
                    deleteButton.Visible = true;
                    deleteButton.Text = "Delete";
                    deleteButton.Disabled = !occupied;
                }
            }
        }
    }

    /// <summary>
    /// Confirms overwriting the pending occupied save slot and triggers saving.
    /// </summary>
    public void ConfirmOverwrite()
    {
        if (_pendingOverwriteSlot is not int slotNumber)
        {
            HideOverwriteConfirmation();
            return;
        }

        HideOverwriteConfirmation();
        SaveSlotRequested?.Invoke(slotNumber);
        RefreshSlots();
    }

    /// <summary>
    /// Cancels overwriting the pending occupied save slot and keeps the existing save file untouched.
    /// </summary>
    public void CancelOverwrite()
    {
        int? cancelledSlot = _pendingOverwriteSlot;
        HideOverwriteConfirmation();

        if (cancelledSlot.HasValue)
        {
            ShowStatusFeedback($"Overwrite cancelled. Existing save in Slot {cancelledSlot.Value} remained unchanged.");
        }
    }

    /// <summary>
    /// Closes this overlay and notifies listeners to return to the previous screen.
    /// </summary>
    public void CloseMenu()
    {
        HideOverwriteConfirmation();
        Closed?.Invoke();
    }

    private void BuildOverwriteConfirmationDialog()
    {
        FontFile? font = GD.Load<FontFile>(FontPath);

        ColorRect backdrop = new()
        {
            Name = "OverwriteConfirmBackdrop",
            Visible = false,
            ZIndex = 20,
            Color = new Color(0.02f, 0.04f, 0.09f, 0.78f),
            MouseFilter = MouseFilterEnum.Stop
        };
        backdrop.SetAnchorsPreset(LayoutPreset.FullRect);

        CenterContainer centerContainer = new()
        {
            Name = "OverwriteConfirmCenter",
            MouseFilter = MouseFilterEnum.Ignore
        };
        centerContainer.SetAnchorsPreset(LayoutPreset.FullRect);

        PanelContainer dialogPanel = new()
        {
            Name = "OverwriteConfirmPanel",
            CustomMinimumSize = new Vector2(680f, 340f)
        };

        StyleBoxFlat panelStyle = new()
        {
            BgColor = new Color(0.06f, 0.15f, 0.27f, 0.99f),
            BorderColor = new Color(0.95f, 0.68f, 0.22f, 1.0f),
            BorderWidthLeft = 4,
            BorderWidthTop = 4,
            BorderWidthRight = 4,
            BorderWidthBottom = 4,
            CornerRadiusTopLeft = 16,
            CornerRadiusTopRight = 16,
            CornerRadiusBottomRight = 16,
            CornerRadiusBottomLeft = 16
        };
        dialogPanel.AddThemeStyleboxOverride("panel", panelStyle);

        MarginContainer margin = new();
        margin.AddThemeConstantOverride("margin_left", 32);
        margin.AddThemeConstantOverride("margin_top", 24);
        margin.AddThemeConstantOverride("margin_right", 32);
        margin.AddThemeConstantOverride("margin_bottom", 24);

        VBoxContainer vbox = new();
        vbox.AddThemeConstantOverride("separation", 18);

        Label titleLabel = new()
        {
            Name = "OverwriteConfirmTitleLabel",
            Text = "Overwrite Save Slot?",
            HorizontalAlignment = HorizontalAlignment.Center
        };
        if (font != null)
        {
            titleLabel.AddThemeFontOverride("font", font);
        }
        titleLabel.AddThemeFontSizeOverride("font_size", 38);
        titleLabel.AddThemeColorOverride("font_color", new Color(0.98f, 0.84f, 0.28f));

        Label messageLabel = new()
        {
            Name = "OverwriteConfirmMessageLabel",
            Text = "This slot already contains a saved match. Do you want to overwrite it?",
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            AutowrapMode = TextServer.AutowrapMode.WordSmart,
            SizeFlagsVertical = SizeFlags.ExpandFill
        };
        messageLabel.AddThemeFontSizeOverride("font_size", 21);
        messageLabel.AddThemeColorOverride("font_color", new Color(0.90f, 0.94f, 0.99f));

        HBoxContainer buttonRow = new()
        {
            Alignment = BoxContainer.AlignmentMode.Center
        };
        buttonRow.AddThemeConstantOverride("separation", 28);

        Button cancelButton = new()
        {
            Name = "CancelOverwriteButton",
            Text = "Cancel",
            CustomMinimumSize = new Vector2(180f, 52f)
        };
        if (font != null)
        {
            cancelButton.AddThemeFontOverride("font", font);
        }
        cancelButton.AddThemeFontSizeOverride("font_size", 28);
        cancelButton.Pressed += CancelOverwrite;

        Button confirmButton = new()
        {
            Name = "ConfirmOverwriteButton",
            Text = "Overwrite",
            CustomMinimumSize = new Vector2(180f, 52f)
        };
        if (font != null)
        {
            confirmButton.AddThemeFontOverride("font", font);
        }
        confirmButton.AddThemeFontSizeOverride("font_size", 28);
        confirmButton.AddThemeColorOverride("font_color", new Color(1.0f, 0.86f, 0.42f));
        confirmButton.Pressed += ConfirmOverwrite;

        buttonRow.AddChild(cancelButton);
        buttonRow.AddChild(confirmButton);

        vbox.AddChild(titleLabel);
        vbox.AddChild(messageLabel);
        vbox.AddChild(buttonRow);

        margin.AddChild(vbox);
        dialogPanel.AddChild(margin);
        centerContainer.AddChild(dialogPanel);
        backdrop.AddChild(centerContainer);
        AddChild(backdrop);

        _overwriteBackdrop = backdrop;
        _overwriteTitleLabel = titleLabel;
        _overwriteMessageLabel = messageLabel;
        _confirmOverwriteButton = confirmButton;
        _cancelOverwriteButton = cancelButton;
    }

    private void ShowOverwriteConfirmation(SaveSlot slot)
    {
        _pendingOverwriteSlot = slot.SlotNumber;

        string timestamp = slot.LastSavedAt?.ToString("yyyy-MM-dd HH:mm") ?? "Unknown date";
        string existingDetails = string.IsNullOrWhiteSpace(slot.Summary)
            ? $"Saved: {timestamp} ({slot.RelativePath})"
            : $"{slot.Summary} ({timestamp})";

        if (_overwriteTitleLabel != null)
        {
            _overwriteTitleLabel.Text = $"Overwrite Slot {slot.SlotNumber}?";
        }

        if (_overwriteMessageLabel != null)
        {
            _overwriteMessageLabel.Text =
                $"Slot {slot.SlotNumber} already contains a saved match:\n{existingDetails}\n\nDo you want to overwrite the existing save file?";
        }

        if (_overwriteBackdrop != null)
        {
            _overwriteBackdrop.Visible = true;
            _cancelOverwriteButton?.GrabFocus();
        }
    }

    private void HideOverwriteConfirmation()
    {
        _pendingOverwriteSlot = null;
        if (_overwriteBackdrop != null)
        {
            _overwriteBackdrop.Visible = false;
        }
    }

    private void ApplyModeTexts()
    {
        if (_mode == SaveSlotsMenuMode.Save)
        {
            if (_titleLabel != null)
            {
                _titleLabel.Text = "Save Game";
            }

            if (_subtitleLabel != null)
            {
                _subtitleLabel.Text = "Select one of the three save slots to store the current match.";
            }

            ShowStatusFeedback("Select a save slot to store the current match.");
        }
        else
        {
            if (_titleLabel != null)
            {
                _titleLabel.Text = "Save Slots";
            }

            if (_subtitleLabel != null)
            {
                _subtitleLabel.Text = "Select one of the three save slots to load or delete a saved match.";
            }
        }
    }

    private void UpdateSlotPreview(int index, SaveSlot slot)
    {
        TextureRect? previewImage = _previewTextures[index];
        Label? placeholder = _previewPlaceholders[index];

        if (!slot.IsOccupied())
        {
            if (previewImage != null)
            {
                previewImage.Texture = null;
                previewImage.Visible = false;
            }

            if (placeholder != null)
            {
                placeholder.Text = "No Preview";
                placeholder.Visible = true;
            }

            return;
        }

        if (previewImage != null && File.Exists(slot.PreviewImagePath))
        {
            Image image = new();
            if (image.Load(slot.PreviewImagePath) == Error.Ok)
            {
                previewImage.Texture = ImageTexture.CreateFromImage(image);
                previewImage.Visible = true;
                if (placeholder != null)
                {
                    placeholder.Visible = false;
                }

                return;
            }
        }

        if (previewImage != null)
        {
            previewImage.Texture = null;
            previewImage.Visible = false;
        }

        if (placeholder != null)
        {
            placeholder.Text = "Saved Match";
            placeholder.Visible = true;
        }
    }

    private void OnPrimaryButtonPressed(int slotNumber)
    {
        if (_mode == SaveSlotsMenuMode.Save)
        {
            SaveSlot slot = _saveManager.GetSlot(slotNumber);
            if (slot.IsOccupied())
            {
                ShowOverwriteConfirmation(slot);
                return;
            }

            SaveSlotRequested?.Invoke(slotNumber);
            RefreshSlots();
            return;
        }

        OnLoadButtonPressed(slotNumber);
    }

    private void OnLoadButtonPressed(int slotNumber)
    {
        if (LoadSlotRequested != null)
        {
            LoadSlotRequested.Invoke(slotNumber);
            return;
        }

        ShowStatusFeedback($"Slot {slotNumber} selected – loading saved match data will be enabled in Issue #41.");
    }

    private void OnDeleteButtonPressed(int slotNumber)
    {
        if (DeleteSlotRequested != null)
        {
            DeleteSlotRequested.Invoke(slotNumber);
            return;
        }

        ShowStatusFeedback($"Slot {slotNumber} selected – deleting save files will be enabled in Issue #41.");
    }
}
