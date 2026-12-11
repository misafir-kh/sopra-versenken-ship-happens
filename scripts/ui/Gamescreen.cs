using System.Threading.Tasks;
using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using SopraVersenken.Config;
using SopraVersenken.Logic;
using SopraVersenken.Model;
using SopraVersenken.Persistence;
using Orientation = SopraVersenken.Model.Orientation;

namespace SopraVersenken.UI;

/// <summary>
/// Controls the main game screen, dynamically rendering both equal board halves
/// with interactive tile cells, clear grid borders, opponent fog, live match status HUD,
/// the fleet overview HUD, visual ship placement (place, rotate 90°, randomize, move),
/// and combat hit/miss/sunk visuals.
/// </summary>
[Tool]
public partial class Gamescreen : Node
{
	private const string ResultScreenScenePath = "res://scenes/ResultScreen.tscn";
	private const string SaveSlotsScenePath = "res://scenes/SaveSlotsMenu.tscn";
	private const string FontPath = "res://assets/fonts/Freckle_Face/FreckleFace-Regular.ttf";
	private const string WaterTexturePath = "res://assets/textures/tiles/water.png";
	private const string Fire1TexturePath = "res://assets/textures/effects/fire1.png";
	private const string Fire2TexturePath = "res://assets/textures/effects/fire2.png";
	private const string MissCannonballTexturePath = "res://assets/textures/effects/miss_cannonball.png";
	private const string Explosion1TexturePath = "res://assets/textures/effects/explosion1.png";
	private const string Explosion2TexturePath = "res://assets/textures/effects/explosion2.png";
	private const string Explosion3TexturePath = "res://assets/textures/effects/explosion3.png";
	private const double LightningStepDelaySeconds = 2.0;
	private const double ExplosionFrameDurationSeconds = 0.14;

	private const string Ship1x1TexturePath = "res://assets/textures/ships/ship_1x1.png";
	private const string Ship1x1SunkTexturePath = "res://assets/textures/ships/ship_1x1_sunk.png";
	private const string Ship2x1TexturePath = "res://assets/textures/ships/ship_2x1.png";
	private const string Ship2x1SunkTexturePath = "res://assets/textures/ships/ship_2x1_sunk.png";
	private const string Ship3x1TexturePath = "res://assets/textures/ships/ship_3x1.png";
	private const string Ship3x1SunkTexturePath = "res://assets/textures/ships/ship_3x1_sunk.png";
	private const string ShipQuadrantTexturePath = "res://assets/textures/ships/ship_quadrant.png";
	private const string ShipQuadrantSunkTexturePath = "res://assets/textures/ships/ship_quadrant_sunk.png";

	private const float ScreenWidth = 1920f;
	private const float MaxBoardWidth = 860f;
	private const float MaxBoardHeight = 840f;
	private const int GridGap = 3;

	private GridContainer? _opponentGrid;
	private GridContainer? _playerGrid;
	private Control? _opponentShipsLayer;
	private Control? _playerShipsLayer;
	private Control? _opponentEffectsLayer;
	private Control? _playerEffectsLayer;

	private Texture2D? _waterTexture;
	private Texture2D? _fire1Texture;
	private Texture2D? _fire2Texture;
	private Texture2D? _missCannonballTexture;

	private Board? _board;
	private GameStatusHud? _statusHud;
	private FleetOverview? _fleetOverview;

	private Fleet? _playerFleet;
	private PlacementManager? _playerPlacementManager;
	private Ship? _activePlacementShip;
	private Fleet? _opponentFleet;
	private PlacementManager? _aiPlacementManager;
	private AIController? _aiController;
	private Game? _game;
	private GameFlowManager? _gameFlowManager;
	private GameController? _gameController;
	private (int X, int Y)? _hoveredPlayerCell;
	private int _currentTileSize;

	private Control[,]? _opponentCells;
	private Control[,]? _playerCells;
	private readonly List<TextureRect> _activeFireSprites = new();
	private Timer? _fireAnimationTimer;
	private const double AiShotDelaySeconds = 0.99;

	private bool _useAlternateFireFrame;
	private bool _resultTransitionScheduled;
	private bool _isAiTurnRunning;
	private bool _isRoundTransitionRunning;

	private Texture2D? _explosion1Texture;
	private Texture2D? _explosion2Texture;
	private Texture2D? _explosion3Texture;
	private PanelContainer? _lightningCenterBanner;
	private Label? _lightningCenterLabel;
	private int _lightningBannerVersion;

	private static LoadedGameState? _pendingLoadedState;

	private readonly SaveManager _saveManager = new();
	private CanvasLayer? _saveSlotsLayer;
	private SaveSlotsMenu? _activeSaveSlotsMenu;
	private byte[]? _pendingSavePreviewBytes;
	private Label? _saveFeedbackLabel;
	private int _feedbackVersion;

	/// <summary>
	/// Raised when the player left-clicks a specific tile cell on either board half.
	/// </summary>
	public event Action<BoardSide, int, int>? TileClicked;

	/// <summary>
	/// Raised when the player clicks the Save button in the gamescreen navigation bar.
	/// </summary>
	public event Action? SaveRequested;

	/// <summary>
	/// Raised when the player confirms their final ship placement and the AI fleet is placed.
	/// </summary>
	public event Action? PlacementConfirmed;

	/// <summary>
	/// Gets the active game board model backing the displayed grids.
	/// </summary>
	public Board? CurrentBoard => _board;

	/// <summary>
	/// Gets the player's fleet managed during placement and combat.
	/// </summary>
	public Fleet? PlayerFleet => _playerFleet;

	/// <summary>
	/// Gets the placement manager governing the player's ship placement.
	/// </summary>
	public PlacementManager? PlayerPlacementManager => _playerPlacementManager;

	/// <summary>
	/// Gets the AI opponent's fleet.
	/// </summary>
	public Fleet? OpponentFleet => _opponentFleet;

	/// <summary>
	/// Gets the placement manager governing the AI opponent's fleet placement.
	/// </summary>
	public PlacementManager? AIPlacementManager => _aiPlacementManager;

	/// <summary>
	/// Gets the central match state model.
	/// </summary>
	public Game? CurrentGame => _game;

	/// <summary>
	/// Gets the flow manager coordinating phase and round transitions.
	/// </summary>
	public GameFlowManager? FlowManager => _gameFlowManager;

	/// <summary>
	/// Gets the central game controller coordinating player and AI actions.
	/// </summary>
	public GameController? Controller => _gameController;

	/// <summary>
	/// Gets the HUD component displaying current phase, round, active turn, and sunk ship counts.
	/// </summary>
	public GameStatusHud? StatusHud => _statusHud;

	/// <summary>
	/// Gets the HUD component displaying ships to place or remaining ships to sink.
	/// </summary>
	public FleetOverview? FleetOverviewPanel => _fleetOverview;
	public SaveSlotsMenu? ActiveSaveSlotsMenu => _activeSaveSlotsMenu;
	public bool IsSaveSlotsVisible => _saveSlotsLayer != null && IsInstanceValid(_saveSlotsLayer);

	/// <summary>
	/// Stores a loaded match snapshot so the next <see cref="Gamescreen"/> instance initializes directly from it.
	/// </summary>
	public static void SetPendingLoadedState(LoadedGameState loadedState)
	{
			ArgumentNullException.ThrowIfNull(loadedState);
			_pendingLoadedState = loadedState;
	}

	/// <summary>
	/// Initializes grid references, loads the game configuration, renders both board halves,
	/// and connects the scene's HUD panels, Save button, ship placement controls, and combat effect animations.
	/// </summary>
	public override void _Ready()
	{
		_opponentGrid = FindChild("OpponentGrid", recursive: true, owned: false) as GridContainer;
		_playerGrid = FindChild("PlayerGrid", recursive: true, owned: false) as GridContainer;

		_waterTexture = GD.Load<Texture2D>(WaterTexturePath);
		_fire1Texture = GD.Load<Texture2D>(Fire1TexturePath);
		_fire2Texture = GD.Load<Texture2D>(Fire2TexturePath);
		_missCannonballTexture = GD.Load<Texture2D>(MissCannonballTexturePath);
		_explosion1Texture = GD.Load<Texture2D>(Explosion1TexturePath);
		_explosion2Texture = GD.Load<Texture2D>(Explosion2TexturePath);
		_explosion3Texture = GD.Load<Texture2D>(Explosion3TexturePath);

		ConfigManager configManager = new();
		GameConfig config = configManager.GetConfig();
		_board = new Board(config);

		DisplayBoard();

		if (Engine.IsEditorHint())
		{
			return;
		}

				if (_pendingLoadedState != null)
				{
						LoadedGameState loadedState = _pendingLoadedState;
						_pendingLoadedState = null;
						InitializeFromLoadedState(loadedState);
						return;
				}

		_playerFleet = Fleet.FromConfig(BoardSide.Player, config);
		_playerPlacementManager = new PlacementManager(_board.PlayerHalf, _playerFleet);
		_activePlacementShip = _playerFleet.Ships.FirstOrDefault();
		_opponentFleet = Fleet.FromConfig(BoardSide.Opponent, config);
		_aiController = new AIController();
		_aiPlacementManager = _aiController.PlaceFleet(_board, _opponentFleet);

		int totalShipsPerFleet = config.Ships.Sum(ship => ship.Amount);
		_statusHud = GetNodeOrNull<GameStatusHud>("GameStatusHud");
		if (_statusHud != null)
		{
			_statusHud.UpdateSunkShips(0, 0, totalShipsPerFleet);
			_statusHud.SetPlacementPhase();
		}

		_fleetOverview = GetNodeOrNull<FleetOverview>("FleetOverview");
		if (_fleetOverview != null)
		{
			_fleetOverview.ShipSelected += OnPlacementShipSelected;
			_fleetOverview.RotateRequested += OnRotateButtonPressed;
			_fleetOverview.RandomizeRequested += OnRandomizeButtonPressed;
			_fleetOverview.ResetRequested += OnResetButtonPressed;
			_fleetOverview.ConfirmRequested += OnConfirmPlacementButtonPressed;
			_fleetOverview.SetSelectedShip(_activePlacementShip, _playerFleet);
		}

		Button? saveButton = FindChild("ButtonSave", recursive: true, owned: false) as Button;
		if (saveButton != null)
		{
			saveButton.Pressed += RequestSave;
		}

		SetupFireAnimationTimer();
		RefreshCombatVisuals();

		if (_board != null && _playerFleet != null && _opponentFleet != null && _playerPlacementManager != null && _aiPlacementManager != null)
		{
			_game = new Game(config, _board, _playerFleet, _opponentFleet);
			_gameFlowManager = new GameFlowManager();
			_gameController = new GameController(
				_game,
				_playerPlacementManager,
				_aiPlacementManager,
				flowManager: _gameFlowManager,
				aiController: _aiController);
			_gameController.StartGame();
		}
	}

	/// <summary>
	/// Triggers the save request event from the gamescreen navigation bar.
	/// </summary>
		private void InitializeFromLoadedState(LoadedGameState loaded)
		{
				_board = loaded.Game.Board;
				DisplayBoard();

				_playerFleet = loaded.Game.PlayerFleet;
				_opponentFleet = loaded.Game.OpponentFleet;
				_playerPlacementManager = loaded.PlayerPlacementManager;
				_aiPlacementManager = loaded.AiPlacementManager;
				_aiController = loaded.Controller.AiController;
				_game = loaded.Game;
				_gameFlowManager = loaded.Controller.FlowManager;
				_gameController = loaded.Controller;
				_activePlacementShip = loaded.PlayerPlacementConfirmed
						? null
						: _playerFleet.Ships.FirstOrDefault(s => !s.IsPlaced);

				_statusHud = GetNodeOrNull<GameStatusHud>("GameStatusHud");
				_fleetOverview = GetNodeOrNull<FleetOverview>("FleetOverview");
				if (_fleetOverview != null)
				{
						_fleetOverview.ShipSelected += OnPlacementShipSelected;
						_fleetOverview.RotateRequested += OnRotateButtonPressed;
						_fleetOverview.RandomizeRequested += OnRandomizeButtonPressed;
						_fleetOverview.ResetRequested += OnResetButtonPressed;
						_fleetOverview.ConfirmRequested += OnConfirmPlacementButtonPressed;
				}

				Button? saveButton = FindChild("ButtonSave", recursive: true, owned: false) as Button;
				if (saveButton != null)
				{
						saveButton.Pressed += RequestSave;
				}

				SetupFireAnimationTimer();

				if (_game.CurrentPhase == GamePhase.Placement)
				{
						_statusHud?.UpdateSunkShips(0, 0, _playerFleet.TotalShips);
						_statusHud?.SetPlacementPhase();
						_fleetOverview?.SetSelectedShip(_activePlacementShip, _playerFleet);
						_fleetOverview?.ShowPlacementPhase(_playerFleet, isConfirmed: loaded.PlayerPlacementConfirmed);
						RefreshPlayerPlacementVisuals();
						RefreshCombatVisuals();
				}
				else if (_game.CurrentPhase == GamePhase.Attack)
				{
						BoardSide activeTurn = _game.CurrentAttacker ?? _game.FirstParty ?? BoardSide.Player;
						SetAttackPhase(_game.CurrentRound, activeTurn, _playerFleet, _opponentFleet);
						RefreshPlayerPlacementVisuals();
						RefreshCombatVisuals();

						if (activeTurn == BoardSide.Opponent)
						{
								RunAiTurnIfNeeded();
						}
				}
				else
				{
						UpdateSunkShips(_playerFleet, _opponentFleet);
						UpdateRound(_game.CurrentRound);
						RefreshPlayerPlacementVisuals();
						RefreshCombatVisuals();
						ShowResultScreenAfterFinish();
				}
		}

		public void RequestSave()
		{
				SaveRequested?.Invoke();

				if (_game == null)
				{
						return;
				}

				if (_isAiTurnRunning)
				{
						ShowTemporaryStatusMessage("Wait for AI turn to finish before saving.");
						return;
				}

				ShowSaveSlotsMenu();
		}

		public void ShowSaveSlotsMenu()
		{
				if (_game == null || _isAiTurnRunning)
				{
						return;
				}

				if (IsSaveSlotsVisible)
				{
						_activeSaveSlotsMenu?.RefreshSlots();
						return;
				}

				_pendingSavePreviewBytes = CaptureViewportPreviewPng();

				PackedScene? saveSlotsScene = GD.Load<PackedScene>(SaveSlotsScenePath);
				if (saveSlotsScene == null)
				{
						GD.PushError($"Gamescreen: Failed to load '{SaveSlotsScenePath}'.");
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
				if (_game == null || _isAiTurnRunning)
				{
						menu.ShowStatusFeedback("Cannot save while AI is acting.", isError: true);
						return;
				}

				try
				{
						_saveManager.SaveGame(
								slotNumber,
								_game,
								playerPlacementConfirmed: _playerPlacementManager?.IsConfirmed ?? false,
								aiPlacementConfirmed: _aiPlacementManager?.IsConfirmed ?? false,
								previewPngBytes: _pendingSavePreviewBytes);

						menu.RefreshSlots();
						string relativePath = SaveManager.GetRelativeSlotPath(slotNumber);
						menu.ShowStatusFeedback($"Game saved to Slot {slotNumber} ({relativePath})!");
						ShowTemporaryStatusMessage($"Saved to Slot {slotNumber}!");
				}
				catch (Exception ex)
				{
						GD.PushError($"Gamescreen: Failed to save slot {slotNumber}: {ex.Message}");
						menu.ShowStatusFeedback($"Failed to save Slot {slotNumber}: {ex.Message}", isError: true);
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

		private void ShowTemporaryStatusMessage(string message)
		{
				if (_saveFeedbackLabel == null)
				{
						_saveFeedbackLabel = new Label
						{
								Name = "SaveFeedbackLabel",
								Position = new Vector2(1260f, 134f),
								Size = new Vector2(628f, 34f),
								HorizontalAlignment = HorizontalAlignment.Right
						};

						FontFile? font = GD.Load<FontFile>(FontPath);
						if (font != null)
						{
								_saveFeedbackLabel.AddThemeFontOverride("font", font);
						}

						_saveFeedbackLabel.AddThemeFontSizeOverride("font_size", 22);
						_saveFeedbackLabel.AddThemeColorOverride("font_color", new Color(0.98f, 0.88f, 0.45f));
						_saveFeedbackLabel.AddThemeColorOverride("font_outline_color", Colors.Black);
						_saveFeedbackLabel.AddThemeConstantOverride("outline_size", 4);
						AddChild(_saveFeedbackLabel);
				}

				_saveFeedbackLabel.Text = message;
				_saveFeedbackLabel.Visible = true;

				int version = ++_feedbackVersion;
				SceneTreeTimer timer = GetTree().CreateTimer(2.5);
				timer.Timeout += () =>
				{
						if (version == _feedbackVersion && _saveFeedbackLabel != null && IsInstanceValid(_saveFeedbackLabel))
						{
								_saveFeedbackLabel.Visible = false;
						}
				};
		}

	/// <summary>
	/// Dynamically renders both equal halves of the rectangular game board (<c>x * 2y</c> square tiles)
	/// with clear tile borders, a central divider, and fog covering the opponent half.
	/// </summary>
	public void DisplayBoard()
	{
		if (_board == null || _opponentGrid == null || _playerGrid == null)
		{
			GD.PushError("Gamescreen: OpponentGrid or PlayerGrid node was not found.");
			return;
		}

		int halfWidth = _board.PlayerHalf.Width;
		int halfHeight = _board.PlayerHalf.Height;
		int totalHeight = halfHeight * 2;

		_currentTileSize = CalculateSquareTileSize(halfWidth, totalHeight);
		float gridWidth = halfWidth * _currentTileSize + Math.Max(0, halfWidth - 1) * GridGap;
		float halfGridHeight = halfHeight * _currentTileSize + Math.Max(0, halfHeight - 1) * GridGap;
		float startX = (ScreenWidth - gridWidth) / 2f;

		// Top half: opponent board covered with fog
		float opponentStartY = 120f;
		_opponentGrid.Position = new Vector2(startX, opponentStartY);
		_opponentCells = PopulateHalfGrid(_opponentGrid, _board.OpponentHalf, _currentTileSize, coverWithFog: true);

		// Visual divider separating both halves
		float dividerY = opponentStartY + halfGridHeight + 10f;
		CreateOrUpdateDivider(startX, dividerY, gridWidth);

		// Bottom half: player's own board without fog
		float playerStartY = dividerY + 16f;
		_playerGrid.Position = new Vector2(startX, playerStartY);
		_playerCells = PopulateHalfGrid(_playerGrid, _board.PlayerHalf, _currentTileSize, coverWithFog: false);

		Vector2 halfSize = new(gridWidth, halfGridHeight);
		_opponentShipsLayer = EnsureOverlayLayer(_opponentShipsLayer, "OpponentShipsLayer", new Vector2(startX, opponentStartY), halfSize);
		_playerShipsLayer = EnsureOverlayLayer(_playerShipsLayer, "PlayerShipsLayer", new Vector2(startX, playerStartY), halfSize);
		_opponentEffectsLayer = EnsureOverlayLayer(_opponentEffectsLayer, "OpponentEffectsLayer", new Vector2(startX, opponentStartY), halfSize);
		_playerEffectsLayer = EnsureOverlayLayer(_playerEffectsLayer, "PlayerEffectsLayer", new Vector2(startX, playerStartY), halfSize);

		RefreshPlayerPlacementVisuals();
		RefreshCombatVisuals();
	}

	/// <summary>
	/// Synchronizes all visual hit, miss, fog-reveal, and sunk-ship indicators across both board halves
	/// from the current <see cref="Board"/> and fleet states.
	/// </summary>
	public void RefreshCombatVisuals()
	{
		if (_board == null || _opponentCells == null || _playerCells == null)
		{
			return;
		}

		RenderPlacedPlayerShips();
		RenderSunkOpponentShips();

		_activeFireSprites.Clear();
		ClearLayerChildren(_opponentEffectsLayer);
		ClearLayerChildren(_playerEffectsLayer);

		UpdateHalfCombatVisuals(_board.OpponentHalf, _opponentCells, _opponentEffectsLayer, isOpponentHalf: true);
		UpdateHalfCombatVisuals(_board.PlayerHalf, _playerCells, _playerEffectsLayer, isOpponentHalf: false);
	}

	/// <summary>
	/// Updates the visual state of a specific board coordinate after an attack or area effect.
	/// </summary>
	/// <param name="side">The board half containing the updated tile.</param>
	/// <param name="x">The zero-based column index.</param>
	/// <param name="y">The zero-based row index.</param>
	public void UpdateTileVisual(BoardSide side, int x, int y)
	{
		if (_board == null || !_board.GetHalf(side).IsWithinBounds(x, y))
		{
			return;
		}

		RefreshCombatVisuals();
	}

	/// <summary>
	/// Sets the HUD to display the ship placement phase.
	/// </summary>
	public void SetPlacementPhase()
	{
		_statusHud?.SetPlacementPhase();
	}

	/// <summary>
	/// Sets both HUD panels to the placement phase using the player's current fleet.
	/// </summary>
	public void SetPlacementPhase(Fleet playerFleet)
	{
		_statusHud?.SetPlacementPhase();
		_fleetOverview?.ShowPlacementPhase(playerFleet);
	}

	/// <summary>
	/// Updates the fleet overview during the placement phase using the player's current fleet.
	/// </summary>
	public void UpdatePlacementOverview(Fleet playerFleet)
	{
		_fleetOverview?.ShowPlacementPhase(playerFleet);
	}

	/// <summary>
	/// Sets the HUD to display the attack phase along with the current round and active participant.
	/// </summary>
	public void SetAttackPhase(int roundNumber, BoardSide activeTurn)
	{
		_statusHud?.SetAttackPhase(roundNumber, activeTurn);
	}

	/// <summary>
	/// Sets both HUD panels to the attack phase, displaying remaining unsunk ships for both parties.
	/// </summary>
	public void SetAttackPhase(int roundNumber, BoardSide activeTurn, Fleet playerFleet, Fleet opponentFleet)
	{
		_statusHud?.SetAttackPhase(roundNumber, activeTurn);
		_fleetOverview?.ShowAttackPhase(playerFleet, opponentFleet);
	}

	/// <summary>
	/// Updates the fleet overview during the attack phase to show remaining ships for both sides.
	/// </summary>
	public void UpdateAttackOverview(Fleet playerFleet, Fleet opponentFleet)
	{
		_fleetOverview?.ShowAttackPhase(playerFleet, opponentFleet);
	}

	/// <summary>
	/// Updates the displayed round counter during the attack phase.
	/// </summary>
	public void UpdateRound(int roundNumber)
	{
		_statusHud?.UpdateRound(roundNumber);
	}

	/// <summary>
	/// Updates which participant is currently displayed as taking their turn.
	/// </summary>
	public void UpdateActiveTurn(BoardSide activeTurn)
	{
		_statusHud?.UpdateActiveTurn(activeTurn);
	}

	/// <summary>
	/// Updates the sunk ship score counters for both the player and the AI.
	/// </summary>
	public void UpdateSunkShips(int playerSunkEnemyShips, int aiSunkPlayerShips, int? totalShipsPerFleet = null)
	{
		_statusHud?.UpdateSunkShips(playerSunkEnemyShips, aiSunkPlayerShips, totalShipsPerFleet);
	}

	/// <summary>
	/// Updates both the sunk ship score counters and the attack phase fleet overview directly from the current player and AI fleets.
	/// </summary>
	public void UpdateSunkShips(Fleet playerFleet, Fleet opponentFleet)
	{
		_statusHud?.UpdateFromFleets(playerFleet, opponentFleet);
		_fleetOverview?.ShowAttackPhase(playerFleet, opponentFleet);
		RefreshCombatVisuals();
	}

	/// <summary>
	/// Returns the UI container node for a specific tile coordinate so later features can update its visual state.
	/// </summary>
	public Control? GetTileCell(BoardSide side, int x, int y)
	{
		Control[,]? cells = side == BoardSide.Player ? _playerCells : _opponentCells;
		if (cells == null || x < 0 || y < 0 || x >= cells.GetLength(0) || y >= cells.GetLength(1))
		{
			return null;
		}

		return cells[x, y];
	}

	private void OnPlacementShipSelected(Ship ship)
	{
		if (_playerPlacementManager == null || _playerPlacementManager.IsConfirmed || _playerFleet == null)
		{
			return;
		}

		_activePlacementShip = ship;
		_fleetOverview?.SetSelectedShip(_activePlacementShip, _playerFleet);
		RefreshPlayerPlacementVisuals();
	}

	private void OnRotateButtonPressed()
	{
		if (_playerPlacementManager == null ||
			_playerPlacementManager.IsConfirmed ||
			_activePlacementShip == null)
		{
			return;
		}

		bool rotated = _playerPlacementManager.RotateShip(_activePlacementShip);

		if (!rotated)
		{
			return;
		}

		if (_playerFleet != null)
		{
			_fleetOverview?.SetSelectedShip(_activePlacementShip, _playerFleet);
		}

		RefreshPlayerPlacementVisuals();
	}

	/// <summary>
	/// Finalizes the player's ship placement and starts the attack phase (executing the AI's opening turn if selected).
	/// </summary>
		private async void OnConfirmPlacementButtonPressed()
	{
		if (_playerPlacementManager == null ||
			_playerPlacementManager.IsConfirmed ||
			!_playerPlacementManager.CheckAllShipsPlaced() ||
			_board == null ||
			_playerFleet == null ||
			_opponentFleet == null ||
			_aiController == null)
		{
			return;
		}

		_playerPlacementManager.ConfirmPlacement();

		_activePlacementShip = null;
		_hoveredPlayerCell = null;
		_fleetOverview?.SetSelectedShip(null);
		_fleetOverview?.ShowPlacementPhase(_playerFleet, isConfirmed: true);
		RefreshPlayerPlacementVisuals();
		RefreshCombatVisuals();

		if (_game != null && _gameController != null && _playerFleet != null && _opponentFleet != null)
		{
			BoardSide startingParty = _gameController.ConfirmPlacementAndStartAttack();
			SetAttackPhase(_game.CurrentRound, startingParty, _playerFleet, _opponentFleet);
			PlacementConfirmed?.Invoke();

						await ProcessRoundStartLightningAsync();

						if (IsInsideTree() && !_game.IsFinished && _game.CurrentAttacker == BoardSide.Opponent)
						{
								RunAiTurnIfNeeded();
						}

			return;
		}

		PlacementConfirmed?.Invoke();
	}

	/// <summary>
	/// Clears all placed player ships from the board and restores them to the fleet overview.
	/// </summary>
	private void OnResetButtonPressed()
	{
		if (_playerPlacementManager == null || _playerPlacementManager.IsConfirmed || _playerFleet == null)
		{
			return;
		}

		_playerPlacementManager.ResetPlacements();
		_activePlacementShip = null;
		_fleetOverview?.SetSelectedShip(null);
		_fleetOverview?.ShowPlacementPhase(_playerFleet);
		RefreshPlayerPlacementVisuals();
	}

	private void OnRandomizeButtonPressed()
	{
		if (_playerPlacementManager == null || _playerPlacementManager.IsConfirmed || _playerFleet == null)
		{
			return;
		}

		_playerPlacementManager.PlaceFleetRandomly();
		_activePlacementShip = null;
		_fleetOverview?.SetSelectedShip(null, _playerFleet);
		RefreshPlayerPlacementVisuals();
	}

		private async void HandleOpponentCellLeftClick(int x, int y)
		{
				if (_isAiTurnRunning || _isRoundTransitionRunning || _gameController == null || _game == null || _playerFleet == null || _opponentFleet == null)
		{
			return;
		}

		TurnTransitionResult? result = _gameController.HandlePlayerAttack(x, y);
		if (result == null)
		{
			return;
		}

		SyncCombatHudAndBoard();

				if (!_game.IsFinished && result.RoundAdvanced)
				{
						await ProcessRoundStartLightningAsync();
				}

				if (IsInsideTree() && !_game.IsFinished && _game.CurrentAttacker == BoardSide.Opponent)
				{
						RunAiTurnIfNeeded();
				}
	}

	private async void RunAiTurnIfNeeded()
	{
		if (_isAiTurnRunning || _gameController == null || _game == null || _playerFleet == null || _opponentFleet == null)
		{
			return;
		}

		_isAiTurnRunning = true;
		try
		{
			while (IsInsideTree() && !_game.IsFinished && _game.CurrentAttacker == BoardSide.Opponent)
			{
				await ToSignal(GetTree().CreateTimer(AiShotDelaySeconds), SceneTreeTimer.SignalName.Timeout);

				if (!IsInsideTree() || _game.IsFinished || _game.CurrentAttacker != BoardSide.Opponent)
				{
					break;
				}

				TurnTransitionResult? step = _gameController.ExecuteSingleAiAttack();
								SyncCombatHudAndBoard();

								if (step != null && !step.IsMatchFinished && step.RoundAdvanced)
								{
										await ProcessRoundStartLightningAsync();
								}
			}
		}
		finally
		{
			_isAiTurnRunning = false;
		}
	}


		private void EnsureLightningCenterBanner()
		{
				if (_lightningCenterBanner != null && IsInstanceValid(_lightningCenterBanner))
				{
						return;
				}

				PanelContainer banner = new()
				{
						Name = "LightningCenterBanner",
						MouseFilter = Control.MouseFilterEnum.Ignore,
						ZIndex = 50,
						Visible = false
				};

				// Centered across the 1920x1080 gamescreen
				banner.Position = new Vector2(360f, 24f);
				banner.CustomMinimumSize = new Vector2(1200f, 110f);
				banner.Size = new Vector2(1200f, 110f);

				StyleBoxFlat panelStyle = new()
				{
						BgColor = new Color(0.05f, 0.11f, 0.20f, 0.92f),
						BorderColor = new Color(0.98f, 0.82f, 0.26f, 0.98f),
						BorderWidthLeft = 3,
						BorderWidthTop = 3,
						BorderWidthRight = 3,
						BorderWidthBottom = 3,
						CornerRadiusTopLeft = 10,
						CornerRadiusTopRight = 10,
						CornerRadiusBottomLeft = 10,
						CornerRadiusBottomRight = 10
				};
				banner.AddThemeStyleboxOverride("panel", panelStyle);

				Label label = new()
				{
						Name = "LightningCenterLabel",
						HorizontalAlignment = HorizontalAlignment.Center,
						VerticalAlignment = VerticalAlignment.Center,
						AutowrapMode = TextServer.AutowrapMode.WordSmart,
						MouseFilter = Control.MouseFilterEnum.Ignore
				};
				label.SetAnchorsPreset(Control.LayoutPreset.FullRect);
				label.AddThemeConstantOverride("margin_left", 24);
				label.AddThemeConstantOverride("margin_right", 24);
				label.AddThemeConstantOverride("margin_top", 12);
				label.AddThemeConstantOverride("margin_bottom", 12);

				FontFile? font = GD.Load<FontFile>(FontPath);
				if (font != null)
				{
						label.AddThemeFontOverride("font", font);
				}

				label.AddThemeFontSizeOverride("font_size", 28);
				label.AddThemeColorOverride("font_color", new Color(1.0f, 0.94f, 0.62f));
				label.AddThemeColorOverride("font_outline_color", Colors.Black);
				label.AddThemeConstantOverride("outline_size", 5);

				banner.AddChild(label);
				AddChild(banner);

				_lightningCenterBanner = banner;
				_lightningCenterLabel = label;
		}

		private void ShowCenteredEventMessage(string message, double? autoHideSeconds = null)
		{
				if (!IsInsideTree() || string.IsNullOrWhiteSpace(message))
				{
						return;
				}

				EnsureLightningCenterBanner();
				if (_lightningCenterBanner == null || _lightningCenterLabel == null)
				{
						return;
				}

				int version = ++_lightningBannerVersion;
				_lightningCenterLabel.Text = message;
				_lightningCenterBanner.Visible = true;

				if (autoHideSeconds.HasValue && autoHideSeconds.Value > 0)
				{
						SceneTreeTimer timer = GetTree().CreateTimer(autoHideSeconds.Value);
						timer.Timeout += () =>
						{
								if (IsInsideTree() &&
									version == _lightningBannerVersion &&
									_lightningCenterBanner != null &&
									IsInstanceValid(_lightningCenterBanner))
								{
										_lightningCenterBanner.Visible = false;
								}
						};
				}
		}

		private void HideCenteredEventMessage()
		{
				_lightningBannerVersion++;
				if (_lightningCenterBanner != null && IsInstanceValid(_lightningCenterBanner))
				{
						_lightningCenterBanner.Visible = false;
				}
		}

		private async Task PlayExplosionSequenceAsync(
				BoardSide targetSide,
				IEnumerable<(int X, int Y)> coords)
		{
				if (!IsInsideTree() || _currentTileSize <= 0)
				{
						return;
				}

				Control? effectsLayer = targetSide == BoardSide.Opponent
						? _opponentEffectsLayer
						: _playerEffectsLayer;

				if (effectsLayer == null || !IsInstanceValid(effectsLayer))
				{
						return;
				}

				Texture2D?[] frames = { _explosion1Texture, _explosion2Texture, _explosion3Texture };
				if (frames.All(t => t == null))
				{
						return;
				}

				List<(int X, int Y)> uniqueCoords = coords.Distinct().ToList();
				if (uniqueCoords.Count == 0)
				{
						return;
				}

				int step = _currentTileSize + GridGap;
				float size = _currentTileSize * 0.92f;
				float offset = (_currentTileSize - size) / 2f;

				List<TextureRect> sprites = new(uniqueCoords.Count);
				foreach ((int x, int y) in uniqueCoords)
				{
						TextureRect sprite = new()
						{
								Texture = frames.FirstOrDefault(t => t != null),
								Position = new Vector2(x * step + offset, y * step + offset),
								Size = new Vector2(size, size),
								ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
								StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
								ZIndex = 20,
								MouseFilter = Control.MouseFilterEnum.Ignore
						};
						effectsLayer.AddChild(sprite);
						sprites.Add(sprite);
				}

				try
				{
						foreach (Texture2D? frame in frames)
						{
								if (!IsInsideTree() || frame == null)
								{
										continue;
								}

								foreach (TextureRect sprite in sprites)
								{
										if (IsInstanceValid(sprite))
										{
												sprite.Texture = frame;
										}
								}

								await ToSignal(GetTree().CreateTimer(ExplosionFrameDurationSeconds), SceneTreeTimer.SignalName.Timeout);
						}
				}
				finally
				{
						foreach (TextureRect sprite in sprites)
						{
								if (IsInstanceValid(sprite))
								{
										sprite.QueueFree();
								}
						}
				}
		}

		private static string FormatPartyLightning(string partyLabel, object? partyEvent, MultiAttackOutcome? strike)
		{
				if (strike != null && strike.TileOutcomes.Count > 0)
				{
						var center = strike.TileOutcomes[0].TargetTile;
						return $"{partyLabel}: ({center.X},{center.Y})";
				}

				if (partyEvent != null)
				{
						var type = partyEvent.GetType();
						string? messageType = type.GetProperty("MessageType")?.GetValue(partyEvent)?.ToString();
						string? errorText = type.GetProperty("Error")?.GetValue(partyEvent)?.ToString();

						if (string.Equals(messageType, "NO_LIGHTNING", StringComparison.OrdinalIgnoreCase))
						{
								return $"{partyLabel}: No lightning";
						}

						if (string.Equals(messageType, "REQUEST_ERROR", StringComparison.OrdinalIgnoreCase))
						{
								return string.IsNullOrWhiteSpace(errorText)
										? $"{partyLabel}: Request error"
										: $"{partyLabel}: Error ({errorText})";
						}

						string? statusMessage = type.GetProperty("StatusMessage")?.GetValue(partyEvent)?.ToString();
						if (!string.IsNullOrWhiteSpace(statusMessage))
						{
								return $"{partyLabel}: {statusMessage}";
						}
				}

				return $"{partyLabel}: No lightning";
		}

		private async Task ProcessRoundStartLightningAsync()
		{
				if (_isRoundTransitionRunning || _gameController == null || _game == null)
				{
						return;
				}

				_isRoundTransitionRunning = true;
				try
				{
						ShowCenteredEventMessage($"Round {_game.CurrentRound}: Checking lightning...");
						await ToSignal(GetTree().CreateTimer(LightningStepDelaySeconds), SceneTreeTimer.SignalName.Timeout);
						if (!IsInsideTree())
						{
								return;
						}

						RoundLightningExecutionResult execution = await _gameController.ProcessRoundStartLightningAsync();
						if (!IsInsideTree())
						{
								return;
						}

						if (execution.ServerResult.WasAttempted)
						{
								if (execution.PlayerStrikeOutcome != null)
								{
										await PlayExplosionSequenceAsync(
												BoardSide.Player,
												execution.PlayerStrikeOutcome.TileOutcomes.Select(o => (o.TargetTile.X, o.TargetTile.Y)));
								}

								if (!IsInsideTree())
								{
										return;
								}

								if (execution.AiStrikeOutcome != null)
								{
										await PlayExplosionSequenceAsync(
												BoardSide.Opponent,
												execution.AiStrikeOutcome.TileOutcomes.Select(o => (o.TargetTile.X, o.TargetTile.Y)));
								}

								if (!IsInsideTree())
								{
										return;
								}

								SyncCombatHudAndBoard();

								string message;
								if (execution.ServerResult.ConnectionFailed)
								{
										message = $"Round {execution.RoundNumber}: Lightning server unavailable";
								}
								else if (!execution.HasAnyStrike &&
										 string.Equals(execution.ServerResult.PlayerEvent?.GetType().GetProperty("MessageType")?.GetValue(execution.ServerResult.PlayerEvent)?.ToString(), "NO_LIGHTNING", StringComparison.OrdinalIgnoreCase) &&
										 string.Equals(execution.ServerResult.AiEvent?.GetType().GetProperty("MessageType")?.GetValue(execution.ServerResult.AiEvent)?.ToString(), "NO_LIGHTNING", StringComparison.OrdinalIgnoreCase))
								{
										message = $"Round {execution.RoundNumber}: No lightning";
								}
								else
								{
										string playerPart = FormatPartyLightning("Player", execution.ServerResult.PlayerEvent, execution.PlayerStrikeOutcome);
										string aiPart = FormatPartyLightning("AI", execution.ServerResult.AiEvent, execution.AiStrikeOutcome);
										message = $"Round {execution.RoundNumber}: {playerPart} | {aiPart}";
								}

								ShowCenteredEventMessage(message);

								await ToSignal(GetTree().CreateTimer(LightningStepDelaySeconds), SceneTreeTimer.SignalName.Timeout);
								if (!IsInsideTree())
								{
										return;
								}
						}
						else
						{
								SyncCombatHudAndBoard();
						}

						HideCenteredEventMessage();
				}
				finally
				{
						_isRoundTransitionRunning = false;
				}
		}
	private void SyncCombatHudAndBoard()
	{
		if (_game == null || _playerFleet == null || _opponentFleet == null)
		{
			return;
		}

		UpdateSunkShips(_playerFleet, _opponentFleet);
		UpdateRound(_game.CurrentRound);

		if (_game.CurrentAttacker.HasValue)
		{
			UpdateActiveTurn(_game.CurrentAttacker.Value);
		}

				if (_game.IsFinished)
				{
						ShowResultScreenAfterFinish();
				}
	}

	public void ShowResultScreenAfterFinish()
		{
				if (_game == null || _gameController == null || !_game.IsFinished || _resultTransitionScheduled)
				{
						return;
				}

				_resultTransitionScheduled = true;
				ResultScreen.SetPendingController(_gameController);

				SceneTreeTimer timer = GetTree().CreateTimer(1.1);
				timer.Timeout += () =>
				{
						if (IsInsideTree())
						{
								GetTree().ChangeSceneToFile(ResultScreenScenePath);
						}
				};
		}

		private void HandlePlayerCellLeftClick(int x, int y)
	{
		if (_playerPlacementManager == null || _playerPlacementManager.IsConfirmed || _board == null || _playerFleet == null)
		{
			return;
		}

		Tile clickedTile = _board.PlayerHalf.GetTile(x, y);
		Ship? existingShipAtTile = _playerFleet.GetShipAt(clickedTile);

		// Clicking a different placed ship always selects it for moving or rotating
		if (existingShipAtTile != null && !ReferenceEquals(existingShipAtTile, _activePlacementShip))
		{
			_activePlacementShip = existingShipAtTile;
			_fleetOverview?.SetSelectedShip(_activePlacementShip, _playerFleet);
			RefreshPlayerPlacementVisuals();
			return;
		}

		if (_activePlacementShip == null)
		{
			return;
		}

		bool placedOrMoved = _activePlacementShip.IsPlaced
			? _playerPlacementManager.RepositionShip(_activePlacementShip, x, y)
			: _playerPlacementManager.PlaceShip(_activePlacementShip, x, y, _activePlacementShip.Orientation);

		if (!placedOrMoved)
		{
			return;
		}

		_activePlacementShip = _playerFleet.Ships.FirstOrDefault(s => !s.IsPlaced);
		_fleetOverview?.SetSelectedShip(_activePlacementShip, _playerFleet);
		RefreshPlayerPlacementVisuals();
	}

	private Control EnsureOverlayLayer(Control? existingLayer, string layerName, Vector2 position, Vector2 size)
	{
		if (existingLayer == null)
		{
			existingLayer = new Control
			{
				Name = layerName,
				MouseFilter = Control.MouseFilterEnum.Ignore
			};
			AddChild(existingLayer);
		}

		existingLayer.Position = position;
		existingLayer.Size = size;
		return existingLayer;
	}

	private void RefreshPlayerPlacementVisuals()
	{
		if (_playerCells == null || _board == null || _playerFleet == null)
		{
			return;
		}

		RenderPlacedPlayerShips();

		int width = _board.PlayerHalf.Width;
		int height = _board.PlayerHalf.Height;

		HashSet<(int X, int Y)> occupiedCoords = new();
		HashSet<(int X, int Y)> movingShipCoords = new();

		foreach (Ship ship in _playerFleet.Ships.Where(s => s.IsPlaced))
		{
			bool isMovingShip = ReferenceEquals(ship, _activePlacementShip);
			foreach (Tile tile in ship.OccupiedTiles)
			{
				occupiedCoords.Add((tile.X, tile.Y));
				if (isMovingShip)
				{
					movingShipCoords.Add((tile.X, tile.Y));
				}
			}
		}

		HashSet<(int X, int Y)> previewCoords = new();
		bool previewValid = false;

		if (_activePlacementShip != null &&
			_playerPlacementManager != null &&
			!_playerPlacementManager.IsConfirmed &&
			_hoveredPlayerCell is var (hx, hy))
		{
			previewValid = _playerPlacementManager.ValidatePlacement(
				_activePlacementShip,
				hx,
				hy,
				_activePlacementShip.Orientation);

			foreach ((int px, int py) in _activePlacementShip.GetOccupiedCoordinates(hx, hy, _activePlacementShip.Orientation))
			{
				if (_board.PlayerHalf.IsWithinBounds(px, py))
				{
					previewCoords.Add((px, py));
				}
			}
		}

		for (int y = 0; y < height; y++)
		{
			for (int x = 0; x < width; x++)
			{
				Control cell = _playerCells[x, y];
				Panel? overlay = cell.GetNodeOrNull<Panel>("GridBorder");
				if (overlay?.GetThemeStylebox("panel") is not StyleBoxFlat style)
				{
					continue;
				}

				bool isPreview = previewCoords.Contains((x, y));
				bool isOccupied = occupiedCoords.Contains((x, y));
				bool isMoving = movingShipCoords.Contains((x, y));

				if (isPreview)
				{
					style.BgColor = previewValid
						? new Color(0.20f, 0.85f, 0.42f, 0.52f)
						: new Color(0.92f, 0.24f, 0.24f, 0.56f);
					style.BorderColor = previewValid
						? new Color(0.55f, 1.0f, 0.70f, 1.0f)
						: new Color(1.0f, 0.45f, 0.45f, 1.0f);
				}
				else if (isMoving)
				{
					style.BgColor = new Color(0.95f, 0.78f, 0.25f, 0.35f);
					style.BorderColor = new Color(1.0f, 0.90f, 0.45f, 1.0f);
				}
				else if (isOccupied)
				{
					style.BgColor = new Color(0.12f, 0.36f, 0.58f, 0.22f);
					style.BorderColor = new Color(0.55f, 0.82f, 1.0f, 0.90f);
				}
				else
				{
					style.BgColor = new Color(0f, 0f, 0f, 0f);
					style.BorderColor = new Color(0.04f, 0.18f, 0.34f, 0.85f);
				}
			}
		}
	}

	private void RenderPlacedPlayerShips()
	{
		if (_playerShipsLayer == null || _playerFleet == null || _currentTileSize <= 0)
		{
			return;
		}

		ClearLayerChildren(_playerShipsLayer);

		foreach (Ship ship in _playerFleet.Ships.Where(s => s.IsPlaced))
		{
			bool isSelected = ReferenceEquals(ship, _activePlacementShip);
			Control holder = CreateShipVisualHolder(ship, useSunkTexture: ship.IsSunk(), highlightAsSelected: isSelected);
			_playerShipsLayer.AddChild(holder);
		}

		if (_activePlacementShip != null &&
			!_activePlacementShip.IsPlaced &&
			_playerPlacementManager != null &&
			!_playerPlacementManager.IsConfirmed &&
			_board != null &&
			_hoveredPlayerCell is var (hx, hy) &&
			_board.PlayerHalf.IsWithinBounds(hx, hy))
		{
			bool isValid = _playerPlacementManager.ValidatePlacement(
				_activePlacementShip,
				hx,
				hy,
				_activePlacementShip.Orientation);
			Control ghostHolder = CreateShipVisualHolder(
				_activePlacementShip,
				useSunkTexture: false,
				highlightAsSelected: false,
				overrideStartX: hx,
				overrideStartY: hy,
				isGhostPreview: true,
				isGhostValid: isValid);
			_playerShipsLayer.AddChild(ghostHolder);
		}
	}

	private void RenderSunkOpponentShips()
	{
		if (_opponentShipsLayer == null || _opponentFleet == null || _currentTileSize <= 0)
		{
			return;
		}

		ClearLayerChildren(_opponentShipsLayer);

		// Only completely sunk enemy ships are revealed on the opponent board half
		foreach (Ship ship in _opponentFleet.Ships.Where(s => s.IsPlaced && s.IsSunk()))
		{
			Control holder = CreateShipVisualHolder(ship, useSunkTexture: true, highlightAsSelected: false);
			_opponentShipsLayer.AddChild(holder);
		}
	}

	private Control CreateShipVisualHolder(
		Ship ship,
		bool useSunkTexture,
		bool highlightAsSelected,
		int? overrideStartX = null,
		int? overrideStartY = null,
		bool isGhostPreview = false,
		bool isGhostValid = true)
	{
		int step = _currentTileSize + GridGap;
		int startX = overrideStartX ?? ship.StartX;
		int startY = overrideStartY ?? ship.StartY;
		int cols = ship.Type.IsQuadrant
			? 2
			: (ship.Orientation == Orientation.Horizontal ? ship.Type.Length : 1);
		int rows = ship.Type.IsQuadrant
			? 2
			: (ship.Orientation == Orientation.Vertical ? ship.Type.Length : 1);

		float width = cols * _currentTileSize + Math.Max(0, cols - 1) * GridGap;
		float height = rows * _currentTileSize + Math.Max(0, rows - 1) * GridGap;

		Control holder = new()
		{
			Position = new Vector2(startX * step, startY * step),
			Size = new Vector2(width, height),
			MouseFilter = Control.MouseFilterEnum.Ignore
		};

		TextureRect sprite = new()
		{
			Texture = LoadShipTexture(ship.Type, useSunkTexture),
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.Scale,
			MouseFilter = Control.MouseFilterEnum.Ignore
		};

		if (isGhostPreview)
		{
			sprite.Modulate = isGhostValid
				? new Color(0.75f, 1.0f, 0.82f, 0.68f)
				: new Color(1.0f, 0.55f, 0.55f, 0.62f);
		}
		else if (highlightAsSelected)
		{
			sprite.Modulate = new Color(1.0f, 0.95f, 0.65f, 0.82f);
		}
		else if (useSunkTexture)
		{
			sprite.Modulate = new Color(0.92f, 0.72f, 0.72f, 0.96f);
		}

		if (ship.Type.IsQuadrant)
		{
			sprite.Size = new Vector2(width, height);
			sprite.PivotOffset = new Vector2(width / 2f, height / 2f);
			sprite.Position = Vector2.Zero;
			sprite.RotationDegrees = ship.Orientation == Orientation.Vertical ? 90f : 0f;
		}
		else if (ship.Type.Length >= 1 && ship.Orientation == Orientation.Horizontal)
		{
			sprite.Size = new Vector2(height, width);
			sprite.PivotOffset = new Vector2(height / 2f, width / 2f);
			sprite.Position = new Vector2((width - height) / 2f, (height - width) / 2f);
			sprite.RotationDegrees = 90f;
		}
		else
		{
			sprite.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		}

		holder.AddChild(sprite);
		return holder;
	}

	private void UpdateHalfCombatVisuals(
		BoardHalf half,
		Control[,] cells,
		Control? effectsLayer,
		bool isOpponentHalf)
	{
		int step = _currentTileSize + GridGap;

		for (int y = 0; y < half.Height; y++)
		{
			for (int x = 0; x < half.Width; x++)
			{
				Tile tile = half.GetTile(x, y);
				Control cell = cells[x, y];
				string overlayName = isOpponentHalf ? "FogOverlay" : "GridBorder";
				Panel? overlay = cell.GetNodeOrNull<Panel>(overlayName);

				if (overlay?.GetThemeStylebox("panel") is StyleBoxFlat style)
				{
					if (tile.State == TileState.Hit)
					{
						style.BgColor = new Color(0.88f, 0.16f, 0.14f, 0.24f);
						style.BorderColor = new Color(1.0f, 0.36f, 0.24f, 0.98f);
					}
					else if (tile.State == TileState.Miss)
					{
						style.BgColor = new Color(0.06f, 0.18f, 0.30f, 0.28f);
						style.BorderColor = new Color(0.45f, 0.74f, 0.94f, 0.88f);
					}
					else if (isOpponentHalf)
					{
						style.BgColor = new Color(0.65f, 0.74f, 0.82f, 0.80f);
						style.BorderColor = new Color(0.24f, 0.34f, 0.44f, 0.90f);
					}
					else if (_playerPlacementManager is { IsConfirmed: true })
					{
						style.BgColor = new Color(0f, 0f, 0f, 0f);
						style.BorderColor = new Color(0.04f, 0.18f, 0.34f, 0.85f);
					}
				}

				if (effectsLayer == null || !tile.IsAttacked)
				{
					continue;
				}

				if (tile.State == TileState.Miss && _missCannonballTexture != null)
				{
					float markerSize = _currentTileSize * 0.56f;
					float offset = (_currentTileSize - markerSize) / 2f;
					TextureRect missMarker = new()
					{
						Texture = _missCannonballTexture,
						Position = new Vector2(x * step + offset, y * step + offset),
						Size = new Vector2(markerSize, markerSize),
						ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
						StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
						Modulate = new Color(0.92f, 0.96f, 1.0f, 0.92f),
						MouseFilter = Control.MouseFilterEnum.Ignore
					};
					effectsLayer.AddChild(missMarker);
				}
				else if (tile.State == TileState.Hit)
				{
					Texture2D? activeFireTexture = _useAlternateFireFrame ? _fire2Texture : _fire1Texture;
					if (activeFireTexture != null)
					{
						float fireSize = _currentTileSize * 0.78f;
						float offset = (_currentTileSize - fireSize) / 2f;
						TextureRect fireMarker = new()
						{
							Texture = activeFireTexture,
							Position = new Vector2(x * step + offset, y * step + offset),
							Size = new Vector2(fireSize, fireSize),
							ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
							StretchMode = TextureRect.StretchModeEnum.KeepAspectCentered,
							MouseFilter = Control.MouseFilterEnum.Ignore
						};
						effectsLayer.AddChild(fireMarker);
						_activeFireSprites.Add(fireMarker);
					}
				}
			}
		}
	}

	private void SetupFireAnimationTimer()
	{
		if (_fireAnimationTimer != null)
		{
			return;
		}

		_fireAnimationTimer = new Timer
		{
			Name = "FireAnimationTimer",
			WaitTime = 0.35,
			OneShot = false,
			Autostart = true
		};
		_fireAnimationTimer.Timeout += OnFireAnimationTick;
		AddChild(_fireAnimationTimer);
	}

	private void OnFireAnimationTick()
	{
		_useAlternateFireFrame = !_useAlternateFireFrame;
		Texture2D? texture = _useAlternateFireFrame ? _fire2Texture : _fire1Texture;
		if (texture == null)
		{
			return;
		}

		foreach (TextureRect fireSprite in _activeFireSprites)
		{
			if (IsInstanceValid(fireSprite))
			{
				fireSprite.Texture = texture;
			}
		}
	}

	private static void ClearLayerChildren(Control? layer)
	{
		if (layer == null)
		{
			return;
		}

		foreach (Node child in layer.GetChildren())
		{
			layer.RemoveChild(child);
			child.QueueFree();
		}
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

	private static int CalculateSquareTileSize(int columns, int totalRows)
	{
		float maxTileWidth = (MaxBoardWidth - (columns - 1) * GridGap) / columns;
		float maxTileHeight = (MaxBoardHeight - (totalRows - 1) * GridGap) / totalRows;
		return Math.Max(20, (int)MathF.Floor(MathF.Min(maxTileWidth, maxTileHeight)));
	}

	private Control[,] PopulateHalfGrid(GridContainer grid, BoardHalf half, int tileSize, bool coverWithFog)
	{
		foreach (Node child in grid.GetChildren())
		{
			child.QueueFree();
		}

		grid.Columns = half.Width;
		grid.AddThemeConstantOverride("h_separation", GridGap);
		grid.AddThemeConstantOverride("v_separation", GridGap);

		Control[,] cells = new Control[half.Width, half.Height];

		for (int y = 0; y < half.Height; y++)
		{
			for (int x = 0; x < half.Width; x++)
			{
				Control cell = CreateTileCell(half.Side, x, y, tileSize, coverWithFog);
				grid.AddChild(cell);
				cells[x, y] = cell;
			}
		}

		return cells;
	}

	private Control CreateTileCell(BoardSide side, int x, int y, int tileSize, bool coverWithFog)
	{
		int tileX = x;
		int tileY = y;

		Control cell = new()
		{
			Name = $"Tile_{x}_{y}",
			CustomMinimumSize = new Vector2(tileSize, tileSize),
			MouseFilter = Control.MouseFilterEnum.Stop
		};

		if (side == BoardSide.Player)
		{
			cell.MouseEntered += () =>
			{
				_hoveredPlayerCell = (tileX, tileY);
				RefreshPlayerPlacementVisuals();
			};

			cell.MouseExited += () =>
			{
				if (_hoveredPlayerCell == (tileX, tileY))
				{
					_hoveredPlayerCell = null;
					RefreshPlayerPlacementVisuals();
				}
			};
		}

		cell.GuiInput += (@event) =>
		{
			if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
			{
				if (side == BoardSide.Player)
				{
					HandlePlayerCellLeftClick(tileX, tileY);
				}
				else if (side == BoardSide.Opponent)
				{
					HandleOpponentCellLeftClick(tileX, tileY);
				}

				TileClicked?.Invoke(side, tileX, tileY);
			}
		};

		TextureRect waterRect = new()
		{
			Name = "WaterTexture",
			Texture = _waterTexture,
			ExpandMode = TextureRect.ExpandModeEnum.IgnoreSize,
			StretchMode = TextureRect.StretchModeEnum.Scale,
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		waterRect.SetAnchorsPreset(Control.LayoutPreset.FullRect);
		cell.AddChild(waterRect);

		Panel overlayPanel = new()
		{
			Name = coverWithFog ? "FogOverlay" : "GridBorder",
			MouseFilter = Control.MouseFilterEnum.Ignore
		};
		overlayPanel.SetAnchorsPreset(Control.LayoutPreset.FullRect);

		StyleBoxFlat style = new()
		{
			BgColor = coverWithFog
				? new Color(0.65f, 0.74f, 0.82f, 0.80f)
				: new Color(0f, 0f, 0f, 0f),
			BorderColor = coverWithFog
				? new Color(0.24f, 0.34f, 0.44f, 0.90f)
				: new Color(0.04f, 0.18f, 0.34f, 0.85f),
			BorderWidthLeft = 2,
			BorderWidthTop = 2,
			BorderWidthRight = 2,
			BorderWidthBottom = 2
		};
		overlayPanel.AddThemeStyleboxOverride("panel", style);
		cell.AddChild(overlayPanel);

		return cell;
	}

	private void CreateOrUpdateDivider(float x, float y, float width)
	{
		ColorRect? divider = GetNodeOrNull<ColorRect>("HalfDivider");
		if (divider == null)
		{
			divider = new ColorRect { Name = "HalfDivider" };
			AddChild(divider);
		}

		divider.Position = new Vector2(x, y);
		divider.Size = new Vector2(width, 6f);
		divider.Color = new Color(0.90f, 0.73f, 0.30f, 0.95f);
	}
}
