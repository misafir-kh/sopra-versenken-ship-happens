using System;
using Godot;
using SopraVersenken.Model;

namespace SopraVersenken.UI;

/// <summary>
/// Represents the active game phase shown in the gamescreen HUD.
/// </summary>
public enum GamePhaseDisplay
{
    Placement,
    Attack
}

/// <summary>
/// Controls the HUD labels created in the scene to display phase, attack round,
/// active turn, and sunk ship counts for both participants.
/// </summary>
public partial class GameStatusHud : PanelContainer
{
    private Label? _titleLabel;
    private Label? _phaseLabel;
    private Label? _roundLabel;
    private Label? _turnLabel;
    private Label? _playerSunkLabel;
    private Label? _aiSunkLabel;

    private GamePhaseDisplay _currentPhase = GamePhaseDisplay.Placement;
    private int _currentRound = 1;
    private BoardSide _activeTurn = BoardSide.Player;
    private int _playerSunkShips;
    private int _aiSunkShips;
    private int _totalShipsPerFleet;

    /// <summary>
    /// Resolves child label references and initializes the HUD display.
    /// </summary>
    public override void _Ready()
    {
        _titleLabel = GetNodeOrNull<Label>("StatusList/TitleLabel");
        _phaseLabel = GetNodeOrNull<Label>("StatusList/PhaseLabel");
        _roundLabel = GetNodeOrNull<Label>("StatusList/RoundLabel");
        _turnLabel = GetNodeOrNull<Label>("StatusList/TurnLabel");
        _playerSunkLabel = GetNodeOrNull<Label>("StatusList/PlayerSunkLabel");
        _aiSunkLabel = GetNodeOrNull<Label>("StatusList/AiSunkLabel");

        if (_titleLabel != null)
        {
            _titleLabel.Text = "Match Status";
            _titleLabel.AddThemeColorOverride("font_color", new Color(0.96f, 0.82f, 0.38f, 1.0f));
        }

        RefreshDisplay();
    }

    /// <summary>
    /// Switches the HUD into the ship placement phase (hiding the attack round counter).
    /// </summary>
    public void SetPlacementPhase()
    {
        _currentPhase = GamePhaseDisplay.Placement;
        _activeTurn = BoardSide.Player;
        RefreshDisplay();
    }

    /// <summary>
    /// Switches the HUD into the attack phase with the specified round number and active participant.
    /// </summary>
    /// <param name="roundNumber">The current 1-based attack round.</param>
    /// <param name="activeTurn">The participant currently taking their turn.</param>
    public void SetAttackPhase(int roundNumber, BoardSide activeTurn)
    {
        _currentPhase = GamePhaseDisplay.Attack;
        _currentRound = Math.Max(1, roundNumber);
        _activeTurn = activeTurn;
        RefreshDisplay();
    }

    /// <summary>
    /// Updates the displayed attack round number.
    /// </summary>
    /// <param name="roundNumber">The current 1-based round number.</param>
    public void UpdateRound(int roundNumber)
    {
        _currentRound = Math.Max(1, roundNumber);
        RefreshDisplay();
    }

    /// <summary>
    /// Updates which participant is currently taking their turn.
    /// </summary>
    /// <param name="activeTurn">The active participant.</param>
    public void UpdateActiveTurn(BoardSide activeTurn)
    {
        _activeTurn = activeTurn;
        RefreshDisplay();
    }

    /// <summary>
    /// Updates the sunk ship counters for both participants.
    /// </summary>
    /// <param name="playerSunkEnemyShips">Number of AI ships sunk by the player.</param>
    /// <param name="aiSunkPlayerShips">Number of player ships sunk by the AI.</param>
    /// <param name="totalShipsPerFleet">Optional total number of ships per fleet.</param>
    public void UpdateSunkShips(int playerSunkEnemyShips, int aiSunkPlayerShips, int? totalShipsPerFleet = null)
    {
        _playerSunkShips = Math.Max(0, playerSunkEnemyShips);
        _aiSunkShips = Math.Max(0, aiSunkPlayerShips);

        if (totalShipsPerFleet.HasValue)
        {
            _totalShipsPerFleet = Math.Max(0, totalShipsPerFleet.Value);
        }

        RefreshDisplay();
    }

    /// <summary>
    /// Updates the sunk ship counters directly from the current player and AI <see cref="Fleet"/> models.
    /// </summary>
    /// <param name="playerFleet">The player's fleet.</param>
    /// <param name="opponentFleet">The AI opponent's fleet.</param>
    public void UpdateFromFleets(Fleet playerFleet, Fleet opponentFleet)
    {
        ArgumentNullException.ThrowIfNull(playerFleet);
        ArgumentNullException.ThrowIfNull(opponentFleet);

        int playerSunkEnemy = opponentFleet.TotalShips - opponentFleet.GetRemainingShips();
        int aiSunkPlayer = playerFleet.TotalShips - playerFleet.GetRemainingShips();
        UpdateSunkShips(playerSunkEnemy, aiSunkPlayer, opponentFleet.TotalShips);
    }

    private void RefreshDisplay()
    {
        if (_phaseLabel == null || _roundLabel == null || _turnLabel == null || _playerSunkLabel == null || _aiSunkLabel == null)
        {
            return;
        }

        if (_currentPhase == GamePhaseDisplay.Placement)
        {
            _phaseLabel.Text = "Phase: Placement Phase";
            _phaseLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.86f, 0.45f, 1.0f));
            _roundLabel.Visible = false;
            _turnLabel.Text = "Turn: Player (Place Fleet)";
            _turnLabel.AddThemeColorOverride("font_color", new Color(0.55f, 0.95f, 0.65f, 1.0f));
        }
        else
        {
            _phaseLabel.Text = "Phase: Attack Phase";
            _phaseLabel.AddThemeColorOverride("font_color", new Color(1.0f, 0.52f, 0.45f, 1.0f));
            _roundLabel.Visible = true;
            _roundLabel.Text = $"Round: {_currentRound}";

            bool isPlayerTurn = _activeTurn == BoardSide.Player;
            _turnLabel.Text = isPlayerTurn ? "Turn: Player" : "Turn: AI";
            _turnLabel.AddThemeColorOverride(
                "font_color",
                isPlayerTurn
                    ? new Color(0.55f, 0.95f, 0.65f, 1.0f)
                    : new Color(1.0f, 0.65f, 0.38f, 1.0f));
        }

        string totalSuffix = _totalShipsPerFleet > 0 ? $" / {_totalShipsPerFleet}" : string.Empty;
        _playerSunkLabel.Text = $"Player (AI Sunk): {_playerSunkShips}{totalSuffix}";
        _aiSunkLabel.Text = $"AI (Yours Sunk): {_aiSunkShips}{totalSuffix}";
    }
}
