using System;
using System.Linq;
using Godot;
using SopraVersenken.Logic;
using SopraVersenken.Model;

namespace SopraVersenken.UI;

/// <summary>
/// Displays the end-of-match screen with the winning party, match statistics,
/// and actions to save the finished match or return to the start screen.
/// </summary>
public partial class ResultScreen : Control
{
    private const string StartScreenScenePath = "res://scenes/Startscreen.tscn";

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

    private GameController? _gameController;

    public event Action<GameController?>? SaveGameRequested;
    public event Action? ReturnToStartRequested;

    public GameController? Controller => _gameController;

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
    }

    private void OnReturnToStartButtonPressed()
    {
        _pendingController = null;
        ReturnToStartRequested?.Invoke();
        GetTree().ChangeSceneToFile(StartScreenScenePath);
    }
}
