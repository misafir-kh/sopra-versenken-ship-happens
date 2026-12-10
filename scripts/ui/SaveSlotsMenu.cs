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
/// occupancy status/summary, and Load/Save, Delete, and Back controls.
/// </summary>
public partial class SaveSlotsMenu : Control
{
    private readonly SaveManager _saveManager = new();
    private readonly TextureRect?[] _previewTextures = new TextureRect?[SaveManager.SlotCount];
    private readonly Label?[] _previewPlaceholders = new Label?[SaveManager.SlotCount];
    private readonly Label?[] _titleLabels = new Label?[SaveManager.SlotCount];
    private readonly Button?[] _primaryButtons = new Button?[SaveManager.SlotCount];
    private readonly Button?[] _deleteButtons = new Button?[SaveManager.SlotCount];

    private SaveSlotsMenuMode _mode = SaveSlotsMenuMode.Load;
    private bool _isReady;
    private Label? _titleLabel;
    private Label? _subtitleLabel;
    private Label? _feedbackLabel;
    private Button? _backButton;

    /// <summary>
    /// Raised when the player selects a save slot (1..3) to store the current match.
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
    /// Switches the menu into Save mode so players can store the active match in any of the three slots.
    /// </summary>
    public void ConfigureForSave()
    {
        _mode = SaveSlotsMenuMode.Save;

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
    /// Binds all slot controls, connects button signals, and refreshes slot states.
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

        _isReady = true;
        ApplyModeTexts();
        RefreshSlots();
    }

    /// <summary>
    /// Closes the save slot overview when the player presses Escape (<c>ui_cancel</c>).
    /// </summary>
    public override void _UnhandledInput(InputEvent @event)
    {
        if (@event.IsActionPressed("ui_cancel"))
        {
            CloseMenu();
            GetViewport().SetInputAsHandled();
        }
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
    /// Closes this overlay and notifies listeners to return to the previous screen.
    /// </summary>
    public void CloseMenu()
    {
        Closed?.Invoke();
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
