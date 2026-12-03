using System;
using System.Linq;
using Godot;
using SopraVersenken.Config;
using SopraVersenken.Model;

namespace SopraVersenken.UI;

/// <summary>
/// Controls the main game screen, dynamically rendering both equal board halves
/// with interactive tile cells, clear grid borders, opponent fog, live match status HUD,
/// and the fleet overview HUD.
/// </summary>
[Tool]
public partial class Gamescreen : Node
{
	private const string WaterTexturePath = "res://assets/textures/tiles/water.png";
	private const float ScreenWidth = 1920f;
	private const float MaxBoardWidth = 860f;
	private const float MaxBoardHeight = 840f;
	private const int GridGap = 3;

	private GridContainer? _opponentGrid;
	private GridContainer? _playerGrid;
	private Texture2D? _waterTexture;
	private Board? _board;
	private GameStatusHud? _statusHud;
	private FleetOverview? _fleetOverview;

	private Control[,]? _opponentCells;
	private Control[,]? _playerCells;

	/// <summary>
	/// Raised when the player left-clicks a specific tile cell on either board half.
	/// </summary>
	public event Action<BoardSide, int, int>? TileClicked;

	/// <summary>
	/// Raised when the player clicks the Save button in the gamescreen navigation bar.
	/// </summary>
	public event Action? SaveRequested;

	/// <summary>
	/// Gets the active game board model backing the displayed grids.
	/// </summary>
	public Board? CurrentBoard => _board;

	/// <summary>
	/// Gets the HUD component displaying current phase, round, active turn, and sunk ship counts.
	/// </summary>
	public GameStatusHud? StatusHud => _statusHud;

	/// <summary>
	/// Gets the HUD component displaying ships to place or remaining ships to sink.
	/// </summary>
	public FleetOverview? FleetOverviewPanel => _fleetOverview;

	/// <summary>
	/// Initializes grid references, loads the game configuration, renders both board halves,
	/// and connects the scene's HUD panels and Save button.
	/// </summary>
	public override void _Ready()
	{
		_opponentGrid = FindChild("OpponentGrid", recursive: true, owned: false) as GridContainer;
		_playerGrid = FindChild("PlayerGrid", recursive: true, owned: false) as GridContainer;
		_waterTexture = GD.Load<Texture2D>(WaterTexturePath);

		ConfigManager configManager = new();
		GameConfig config = configManager.GetConfig();
		_board = new Board(config);

		DisplayBoard();

		if (Engine.IsEditorHint())
		{
			return;
		}

		int totalShipsPerFleet = config.Ships.Sum(ship => ship.Amount);
		_statusHud = GetNodeOrNull<GameStatusHud>("GameStatusHud");
		if (_statusHud != null)
		{
			_statusHud.UpdateSunkShips(0, 0, totalShipsPerFleet);
			_statusHud.SetPlacementPhase();
		}

		_fleetOverview = GetNodeOrNull<FleetOverview>("FleetOverview");
		_fleetOverview?.ShowPlacementPhase(config);

		Button? saveButton = FindChild("ButtonSave", recursive: true, owned: false) as Button;
		if (saveButton != null)
		{
			saveButton.Pressed += RequestSave;
		}
	}

	/// <summary>
	/// Triggers the save request event from the gamescreen navigation bar.
	/// </summary>
	public void RequestSave()
	{
		SaveRequested?.Invoke();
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

		int tileSize = CalculateSquareTileSize(halfWidth, totalHeight);
		float gridWidth = halfWidth * tileSize + Math.Max(0, halfWidth - 1) * GridGap;
		float halfGridHeight = halfHeight * tileSize + Math.Max(0, halfHeight - 1) * GridGap;
		float startX = (ScreenWidth - gridWidth) / 2f;

		// Top half: opponent board covered with fog
		float opponentStartY = 120f;
		_opponentGrid.Position = new Vector2(startX, opponentStartY);
		_opponentCells = PopulateHalfGrid(_opponentGrid, _board.OpponentHalf, tileSize, coverWithFog: true);

		// Visual divider separating both halves
		float dividerY = opponentStartY + halfGridHeight + 10f;
		CreateOrUpdateDivider(startX, dividerY, gridWidth);

		// Bottom half: player's own board without fog
		float playerStartY = dividerY + 16f;
		_playerGrid.Position = new Vector2(startX, playerStartY);
		_playerCells = PopulateHalfGrid(_playerGrid, _board.PlayerHalf, tileSize, coverWithFog: false);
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
	/// <param name="playerFleet">The player's fleet.</param>
	public void SetPlacementPhase(Fleet playerFleet)
	{
		_statusHud?.SetPlacementPhase();
		_fleetOverview?.ShowPlacementPhase(playerFleet);
	}

	/// <summary>
	/// Updates the fleet overview during the placement phase using the player's current fleet.
	/// </summary>
	/// <param name="playerFleet">The player's fleet.</param>
	public void UpdatePlacementOverview(Fleet playerFleet)
	{
		_fleetOverview?.ShowPlacementPhase(playerFleet);
	}

	/// <summary>
	/// Sets the HUD to display the attack phase along with the current round and active participant.
	/// </summary>
	/// <param name="roundNumber">The current 1-based round number.</param>
	/// <param name="activeTurn">The participant currently taking their turn.</param>
	public void SetAttackPhase(int roundNumber, BoardSide activeTurn)
	{
		_statusHud?.SetAttackPhase(roundNumber, activeTurn);
	}

	/// <summary>
	/// Sets both HUD panels to the attack phase, displaying remaining unsunk ships for both parties.
	/// </summary>
	/// <param name="roundNumber">The current 1-based round number.</param>
	/// <param name="activeTurn">The participant currently taking their turn.</param>
	/// <param name="playerFleet">The player's fleet.</param>
	/// <param name="opponentFleet">The AI opponent's fleet.</param>
	public void SetAttackPhase(int roundNumber, BoardSide activeTurn, Fleet playerFleet, Fleet opponentFleet)
	{
		_statusHud?.SetAttackPhase(roundNumber, activeTurn);
		_fleetOverview?.ShowAttackPhase(playerFleet, opponentFleet);
	}

	/// <summary>
	/// Updates the fleet overview during the attack phase to show remaining ships for both sides.
	/// </summary>
	/// <param name="playerFleet">The player's fleet.</param>
	/// <param name="opponentFleet">The AI opponent's fleet.</param>
	public void UpdateAttackOverview(Fleet playerFleet, Fleet opponentFleet)
	{
		_fleetOverview?.ShowAttackPhase(playerFleet, opponentFleet);
	}

	/// <summary>
	/// Updates the displayed round counter during the attack phase.
	/// </summary>
	/// <param name="roundNumber">The current 1-based round number.</param>
	public void UpdateRound(int roundNumber)
	{
		_statusHud?.UpdateRound(roundNumber);
	}

	/// <summary>
	/// Updates which participant is currently displayed as taking their turn.
	/// </summary>
	/// <param name="activeTurn">The active participant.</param>
	public void UpdateActiveTurn(BoardSide activeTurn)
	{
		_statusHud?.UpdateActiveTurn(activeTurn);
	}

	/// <summary>
	/// Updates the sunk ship score counters for both the player and the AI.
	/// </summary>
	/// <param name="playerSunkEnemyShips">Number of AI ships sunk by the player.</param>
	/// <param name="aiSunkPlayerShips">Number of player ships sunk by the AI.</param>
	/// <param name="totalShipsPerFleet">Optional total ship count per fleet.</param>
	public void UpdateSunkShips(int playerSunkEnemyShips, int aiSunkPlayerShips, int? totalShipsPerFleet = null)
	{
		_statusHud?.UpdateSunkShips(playerSunkEnemyShips, aiSunkPlayerShips, totalShipsPerFleet);
	}

	/// <summary>
	/// Updates both the sunk ship score counters and the attack phase fleet overview directly from the current player and AI fleets.
	/// </summary>
	/// <param name="playerFleet">The player's fleet.</param>
	/// <param name="opponentFleet">The AI opponent's fleet.</param>
	public void UpdateSunkShips(Fleet playerFleet, Fleet opponentFleet)
	{
		_statusHud?.UpdateFromFleets(playerFleet, opponentFleet);
		_fleetOverview?.ShowAttackPhase(playerFleet, opponentFleet);
	}

	/// <summary>
	/// Returns the UI container node for a specific tile coordinate so later features can update its visual state.
	/// </summary>
	/// <param name="side">The board half (<see cref="BoardSide.Player"/> or <see cref="BoardSide.Opponent"/>).</param>
	/// <param name="x">The zero-based column index.</param>
	/// <param name="y">The zero-based row index.</param>
	/// <returns>The matching tile <see cref="Control"/>, or <c>null</c> if out of range.</returns>
	public Control? GetTileCell(BoardSide side, int x, int y)
	{
		Control[,]? cells = side == BoardSide.Player ? _playerCells : _opponentCells;
		if (cells == null || x < 0 || y < 0 || x >= cells.GetLength(0) || y >= cells.GetLength(1))
		{
			return null;
		}

		return cells[x, y];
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

		cell.GuiInput += (@event) =>
		{
			if (@event is InputEventMouseButton { Pressed: true, ButtonIndex: MouseButton.Left })
			{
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
