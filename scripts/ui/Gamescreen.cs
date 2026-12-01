using System;
using Godot;
using SopraVersenken.Config;
using SopraVersenken.Model;

namespace SopraVersenken.UI;

/// <summary>
/// Controls the main game screen, dynamically rendering both equal board halves
/// with interactive tile cells, clear grid borders, and opponent fog.
/// </summary>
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

	private Control[,]? _opponentCells;
	private Control[,]? _playerCells;

	/// <summary>
	/// Raised when the player left-clicks a specific tile cell on either board half.
	/// </summary>
	public event Action<BoardSide, int, int>? TileClicked;

	/// <summary>
	/// Gets the active game board model backing the displayed grids.
	/// </summary>
	public Board? CurrentBoard => _board;

	/// <summary>
	/// Initializes grid references, loads the game configuration, and renders both board halves.
	/// </summary>
	public override void _Ready()
	{
		_opponentGrid = FindChild("OpponentGrid", recursive: true, owned: false) as GridContainer;
		_playerGrid = FindChild("PlayerGrid", recursive: true, owned: false) as GridContainer;
		_waterTexture = GD.Load<Texture2D>(WaterTexturePath);

		RemoveLegacyHelperLabels();

		ConfigManager configManager = new();
		GameConfig config = configManager.GetConfig();
		_board = new Board(config);

		DisplayBoard();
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

	private void RemoveLegacyHelperLabels()
	{
		string[] legacyNames = ["BoardInfoLabel", "OpponentLabel", "PlayerLabel"];
		foreach (string nodeName in legacyNames)
		{
			Node? existing = GetNodeOrNull<Node>(nodeName);
			existing?.QueueFree();
		}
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

		// Forward left-clicks with exact board coordinates for upcoming placement and attack phases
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
