using System;
using System.Linq;
using Godot;
using SopraVersenken.Logic;
using SopraVersenken.Model;
using SopraVersenken.Persistence;

namespace SopraVersenken.UI;

/// <summary>
/// Displays the end-of-match screen with the winning party, match statistics,
/// and actions to save the finished match or return to the start screen.
/// </summary>
public partial class ResultScreen : Control
{
    private const string StartScreenScenePath = "res://scenes/Startscreen.tscn";
    private const string SaveSlotsScenePath = "res://scenes/SaveSlotsMenu.tscn";

    private static GameController? _pendingController;

    private Label? _winnerLabel;
    private Label? _subtitleLabel;
    private Label? _roundsValueLabel;
    private Label? _playerHitShipsLabel;
    private Label? _aiHitShipsLabel;
    private Label? _playerSunkShipsLabel;
    private Label? _aiSunkShipsLabel;
    private Label? _playerLightningLabel;
    private Label? _aiLightningLabel;
    private Button? _saveGameButton;
    private Button? _returnStartButton;

    private readonly SaveManager _saveManager = new();
    private GameController? _gameController;
    private CanvasLayer? _saveSlotsLayer;
    private SaveSlotsMenu? _activeSaveSlotsMenu;
    private byte[]? _pendingSavePreviewBytes;

    public event Action<GameController?>? SaveGameRequested;
    public event Action? ReturnToStartRequested;

    public GameController? Controller => _gameController;
    public SaveSlotsMenu? ActiveSaveSlotsMenu => _activeSaveSlotsMenu;
    public bool IsSaveSlotsVisible => _saveSlotsLayer != null && IsInstanceValid(_saveSlotsLayer);

    public static void SetPendingController(GameController controller)
    {
        ArgumentNullException.ThrowIfNull(controller);
        _pendingController = controller;
    }

    public override void _Ready()
    {
        _winnerLabel = FindChild("WinnerLabel", recursive: true, owned: false) as Label;
        _subtitleLabel = FindChild("SubtitleLabel", recursive: true, owned: false) as Label;
        _roundsValueLabel = FindChild("RoundsValueLabel", recursive: true, owned: false) as Label;
        _playerHitShipsLabel = FindChild("PlayerHitShipsLabel", recursive: true, owned: false) as Label;
        _aiHitShipsLabel = FindChild("AiHitShipsLabel", recursive: true, owned: false) as Label;
        _playerSunkShipsLabel = FindChild("PlayerSunkShipsLabel", recursive: true, owned: false) as Label;
        _aiSunkShipsLabel = FindChild("AiSunkShipsLabel", recursive: true, owned: false) as Label;
        _playerLightningLabel = FindChild("PlayerLightningLabel", recursive: true, owned: false) as Label;
        _aiLightningLabel = FindChild("AiLightningLabel", recursive: true, owned: false) as Label;

        _saveGameButton = FindChild("ButtonSaveGame", recursive: true, owned: false) as Button;
        if (_saveGameButton != null)
        {
            _saveGameButton.Pressed += OnSaveGameButtonPressed;
        }

        _returnStartButton = FindChild("ButtonReturnStart", recursive: true, owned: false) as Button;
        if (_returnStartButton != null)
        {
            _returnStartButton.Pressed += OnReturnToStartButtonPressed;
        }

        if (_pendingController != null)
        {
            SetGameController(_pendingController);
        }
    }

    public void SetGameController(GameController controller)
    {
        ArgumentNullException.ThrowIfNull(controller);
        _gameController = controller;
        DisplayWinner();
        DisplayGameStatistics();
    }

    public void DisplayWinner()
    {
        Game? game = _gameController?.Game;
        if (game == null)
        {
            return;
        }

        BoardSide winner = game.Winner
            ?? (game.OpponentFleet.IsDefeated() ? BoardSide.Player : BoardSide.Opponent);
        bool playerWon = winner == BoardSide.Player;

        if (_winnerLabel != null)
        {
            _winnerLabel.Text = playerWon ? "Victory! You Won!" : "Defeat! AI Won!";
            _winnerLabel.AddThemeColorOverride(
                "font_color",
                playerWon ? new Color(0.98f, 0.84f, 0.28f) : new Color(0.95f, 0.36f, 0.32f));
        }

        if (_subtitleLabel != null)
        {
            _subtitleLabel.Text = playerWon
                ? "All enemy ships have been sunk!"
                : "Your entire fleet has been sunk!";
        }
    }

    public void DisplayGameStatistics()
    {
        Game? game = _gameController?.Game;
        if (game == null)
        {
            return;
        }

        int totalShips = Math.Max(game.PlayerFleet.TotalShips, game.OpponentFleet.TotalShips);
        int playerHitShips = game.OpponentFleet.Ships.Count(ship => ship.HitCount > 0);
        int aiHitShips = game.PlayerFleet.Ships.Count(ship => ship.HitCount > 0);
        int playerSunkShips = game.OpponentFleet.Ships.Count(ship => ship.IsSunk());
        int aiSunkShips = game.PlayerFleet.Ships.Count(ship => ship.IsSunk());

        if (_roundsValueLabel != null)
        {
            _roundsValueLabel.Text = Math.Max(1, game.CurrentRound).ToString();
        }

        if (_playerHitShipsLabel != null)
        {
            _playerHitShipsLabel.Text = $"{playerHitShips} / {totalShips}";
        }

        if (_aiHitShipsLabel != null)
        {
            _aiHitShipsLabel.Text = $"{aiHitShips} / {totalShips}";
        }

        if (_playerSunkShipsLabel != null)
        {
            _playerSunkShipsLabel.Text = $"{playerSunkShips} / {totalShips}";
        }

        if (_aiSunkShipsLabel != null)
        {
            _aiSunkShipsLabel.Text = $"{aiSunkShips} / {totalShips}";
        }

        if (_playerLightningLabel != null)
        {
            _playerLightningLabel.Text = game.PlayerLightningStrikes.ToString();
        }

        if (_aiLightningLabel != null)
        {
            _aiLightningLabel.Text = game.AiLightningStrikes.ToString();
        }
    }

    private void OnSaveGameButtonPressed()
    {
        SaveGameRequested?.Invoke(_gameController);
        ShowSaveSlotsMenu();
    }

    public void ShowSaveSlotsMenu()
    {
        if (IsSaveSlotsVisible)
        {
            _activeSaveSlotsMenu?.RefreshSlots();
            return;
        }

        _pendingSavePreviewBytes = CaptureViewportPreviewPng();

        PackedScene? saveSlotsScene = GD.Load<PackedScene>(SaveSlotsScenePath);
        if (saveSlotsScene == null)
        {
            GD.PushError($"ResultScreen: Failed to load '{SaveSlotsScenePath}'.");
            return;
        }

        SaveSlotsMenu menu = saveSlotsScene.Instantiate<SaveSlotsMenu>();
        menu.ConfigureForSave();
        menu.SaveSlotRequested += slotNumber => HandleSaveSlotSelected(menu, slotNumber);
        menu.Closed += HideSaveSlotsMenu;

        CanvasLayer overlayLayer = new()
        {
            Name = "SaveSlotsOverlayLayer",
            Layer = 5
        };

        overlayLayer.AddChild(menu);
        AddChild(overlayLayer);

        _saveSlotsLayer = overlayLayer;
        _activeSaveSlotsMenu = menu;
    }

    public void HideSaveSlotsMenu()
    {
        if (_saveSlotsLayer != null && IsInstanceValid(_saveSlotsLayer))
        {
            _saveSlotsLayer.QueueFree();
        }

        _saveSlotsLayer = null;
        _activeSaveSlotsMenu = null;
        _pendingSavePreviewBytes = null;
    }

    private void HandleSaveSlotSelected(SaveSlotsMenu menu, int slotNumber)
    {
        Game? game = _gameController?.Game;
        if (game == null)
        {
            menu.ShowStatusFeedback("No finished match data available to save.", isError: true);
            return;
        }

        try
        {
            _saveManager.SaveGame(
                slotNumber,
                game,
                playerPlacementConfirmed: true,
                aiPlacementConfirmed: true,
                previewPngBytes: _pendingSavePreviewBytes);

            menu.RefreshSlots();
            string relativePath = SaveManager.GetRelativeSlotPath(slotNumber);
            menu.ShowStatusFeedback($"Finished match saved to Slot {slotNumber} ({relativePath})!");
        }
        catch (Exception ex)
        {
            menu.ShowStatusFeedback($"Failed to save match: {ex.Message}", isError: true);
        }
    }

    private byte[]? CaptureViewportPreviewPng()
    {
        try
        {
            Image? image = GetViewport()?.GetTexture()?.GetImage();
            if (image == null || image.IsEmpty())
            {
                return null;
            }

            image.Resize(480, 270, Image.Interpolation.Bilinear);
            return image.SavePngToBuffer();
        }
        catch
        {
            return null;
        }
    }

    private void OnReturnToStartButtonPressed()
    {
        HideSaveSlotsMenu();
        _pendingController = null;
        ReturnToStartRequested?.Invoke();
        GetTree().ChangeSceneToFile(StartScreenScenePath);
    }
}
