using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SopraVersenken.Config;
using SopraVersenken.Logic;
using SopraVersenken.Model;

namespace SopraVersenken.Persistence;

/// <summary>
/// Container holding a fully reconstructed match, its logic managers, and metadata after loading a save slot.
/// </summary>
public class LoadedGameState
{
    public Game Game { get; }
    public GameController Controller { get; }
    public PlacementManager PlayerPlacementManager { get; }
    public PlacementManager AiPlacementManager { get; }
    public bool PlayerPlacementConfirmed { get; }
    public bool AiPlacementConfirmed { get; }
    public IReadOnlyDictionary<string, bool> SpecialAbilitiesState { get; }
    public DateTime SavedAt { get; }
    public string Summary { get; }

    public LoadedGameState(
        Game game,
        GameController controller,
        PlacementManager playerPlacementManager,
        PlacementManager aiPlacementManager,
        bool playerPlacementConfirmed,
        bool aiPlacementConfirmed,
        IReadOnlyDictionary<string, bool> specialAbilitiesState,
        DateTime savedAt,
        string summary)
    {
        ArgumentNullException.ThrowIfNull(game);
        ArgumentNullException.ThrowIfNull(controller);
        ArgumentNullException.ThrowIfNull(playerPlacementManager);
        ArgumentNullException.ThrowIfNull(aiPlacementManager);
        ArgumentNullException.ThrowIfNull(specialAbilitiesState);

        Game = game;
        Controller = controller;
        PlayerPlacementManager = playerPlacementManager;
        AiPlacementManager = aiPlacementManager;
        PlayerPlacementConfirmed = playerPlacementConfirmed;
        AiPlacementConfirmed = aiPlacementConfirmed;
        SpecialAbilitiesState = specialAbilitiesState;
        SavedAt = savedAt;
        Summary = summary;
    }
}

/// <summary>
/// Serializable snapshot of a complete match stored in <c>saves/slot_1.json</c> to <c>saves/slot_3.json</c>.
/// </summary>
public class SaveData
{
    public DateTime SavedAt { get; set; }
    public string Summary { get; set; } = string.Empty;
    public GameConfig Config { get; set; } = new();

    public int BoardHalfWidth { get; set; }
    public int BoardHalfHeight { get; set; }

    public GamePhase CurrentPhase { get; set; }
    public int CurrentRound { get; set; }
    public BoardSide? FirstParty { get; set; }
    public BoardSide? CurrentAttacker { get; set; }
    public bool PlayerActedInRound { get; set; }
    public bool AiActedInRound { get; set; }
    public bool HasExtraAttack { get; set; }

    public bool PlayerPlacementConfirmed { get; set; }
    public bool AiPlacementConfirmed { get; set; }

    public bool IsFinished { get; set; }
    public BoardSide? Winner { get; set; }

    public int PlayerAttacksCount { get; set; }
    public int PlayerHitsCount { get; set; }
    public int AiAttacksCount { get; set; }
    public int AiHitsCount { get; set; }

    public int PlayerLightningStrikes { get; set; }
    public int AiLightningStrikes { get; set; }
    public Dictionary<string, bool> SpecialAbilitiesState { get; set; } = new();

    public List<SavedTileData> PlayerTiles { get; set; } = new();
    public List<SavedTileData> OpponentTiles { get; set; } = new();
    public List<SavedShipData> PlayerShips { get; set; } = new();
    public List<SavedShipData> OpponentShips { get; set; } = new();

    /// <summary>
    /// Creates a complete <see cref="SaveData"/> snapshot from the active <see cref="Game"/> state.
    /// </summary>
    public static SaveData FromGame(
        Game game,
        bool playerPlacementConfirmed = false,
        bool aiPlacementConfirmed = false,
        IDictionary<string, bool>? specialAbilitiesState = null,
        DateTime? savedAt = null)
    {
        ArgumentNullException.ThrowIfNull(game);

        DateTime timestamp = savedAt ?? DateTime.Now;
        bool isAttackOrLater = game.CurrentPhase != GamePhase.Placement;
        bool hasExtraAttack = game.CurrentPhase == GamePhase.Attack
            && game.CurrentAttacker.HasValue
            && (game.CurrentAttacker.Value == BoardSide.Player
                ? game.PlayerActedInRound
                : game.AiActedInRound);

        return new SaveData
        {
            SavedAt = timestamp,
            Summary = BuildSummary(game),
            Config = game.Config,
            BoardHalfWidth = game.Board.HalfWidth,
            BoardHalfHeight = game.Board.HalfHeight,
            CurrentPhase = game.CurrentPhase,
            CurrentRound = game.CurrentRound,
            FirstParty = game.FirstParty,
            CurrentAttacker = game.CurrentAttacker,
            PlayerActedInRound = game.PlayerActedInRound,
            AiActedInRound = game.AiActedInRound,
            HasExtraAttack = hasExtraAttack,
            PlayerPlacementConfirmed = playerPlacementConfirmed || isAttackOrLater,
            AiPlacementConfirmed = aiPlacementConfirmed || isAttackOrLater || game.OpponentFleet.AllShipsPlaced,
            IsFinished = game.IsFinished,
            Winner = game.Winner,
            PlayerAttacksCount = game.PlayerAttacksCount,
            PlayerHitsCount = game.PlayerHitsCount,
            AiAttacksCount = game.AiAttacksCount,
            AiHitsCount = game.AiHitsCount,
            PlayerLightningStrikes = game.PlayerLightningStrikes,
            AiLightningStrikes = game.AiLightningStrikes,
            SpecialAbilitiesState = specialAbilitiesState != null
                ? new Dictionary<string, bool>(specialAbilitiesState)
                : new Dictionary<string, bool>(),
            PlayerTiles = CaptureHalfTiles(game.Board.PlayerHalf),
            OpponentTiles = CaptureHalfTiles(game.Board.OpponentHalf),
            PlayerShips = CaptureFleetShips(game.PlayerFleet),
            OpponentShips = CaptureFleetShips(game.OpponentFleet)
        };
    }

    /// <summary>
    /// Validates this snapshot and reconstructs the complete <see cref="LoadedGameState"/>
    /// (board, tiles, fleets, hits, phase, round, turn flags, statistics, and AI knowledge).
    /// </summary>
    /// <exception cref="InvalidDataException">Thrown when any saved configuration, tile, ship, or phase data is invalid.</exception>
    public LoadedGameState RestoreGame()
    {
        if (Config == null || !ConfigManager.IsValidConfig(Config))
        {
            throw new InvalidDataException("Saved game configuration is missing or invalid.");
        }

        if (BoardHalfWidth != Config.BoardHalfWidth || BoardHalfHeight != Config.BoardHalfHeight)
        {
            throw new InvalidDataException("Saved board dimensions do not match the saved game configuration.");
        }

        if (!Enum.IsDefined(CurrentPhase))
        {
            throw new InvalidDataException("Saved game phase is invalid.");
        }

        if (FirstParty.HasValue && !Enum.IsDefined(FirstParty.Value))
        {
            throw new InvalidDataException("Saved starting party is invalid.");
        }

        if (CurrentAttacker.HasValue && !Enum.IsDefined(CurrentAttacker.Value))
        {
            throw new InvalidDataException("Saved active attacker is invalid.");
        }

        if (Winner.HasValue && !Enum.IsDefined(Winner.Value))
        {
            throw new InvalidDataException("Saved match winner is invalid.");
        }

        Board board = new(Config);
        Fleet playerFleet = Fleet.FromConfig(BoardSide.Player, Config);
        Fleet opponentFleet = Fleet.FromConfig(BoardSide.Opponent, Config);

        RestoreFleetShips(board.PlayerHalf, playerFleet, PlayerShips, "player");
        RestoreFleetShips(board.OpponentHalf, opponentFleet, OpponentShips, "opponent");

        RestoreHalfTiles(board.PlayerHalf, PlayerTiles, "player");
        RestoreHalfTiles(board.OpponentHalf, OpponentTiles, "opponent");

        GamePhase effectivePhase = IsFinished ? GamePhase.Finished : CurrentPhase;
        BoardSide? effectiveWinner = Winner;
        if (effectivePhase == GamePhase.Finished && effectiveWinner == null)
        {
            if (opponentFleet.IsDefeated())
            {
                effectiveWinner = BoardSide.Player;
            }
            else if (playerFleet.IsDefeated())
            {
                effectiveWinner = BoardSide.Opponent;
            }
            else
            {
                throw new InvalidDataException("Saved finished match has no valid winner.");
            }
        }

        bool playerActed = PlayerActedInRound;
        bool aiActed = AiActedInRound;
        if (effectivePhase == GamePhase.Attack && HasExtraAttack && CurrentAttacker.HasValue)
        {
            if (CurrentAttacker.Value == BoardSide.Player)
            {
                playerActed = true;
            }
            else
            {
                aiActed = true;
            }
        }

        Game game = new(Config, board, playerFleet, opponentFleet);
        try
        {
            game.RestoreState(
                effectivePhase,
                CurrentRound,
                FirstParty,
                CurrentAttacker,
                playerActed,
                aiActed,
                effectiveWinner,
                PlayerAttacksCount,
                PlayerHitsCount,
                AiAttacksCount,
                AiHitsCount,
                PlayerLightningStrikes,
                AiLightningStrikes);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException)
        {
            throw new InvalidDataException($"Saved match progression state is inconsistent: {ex.Message}", ex);
        }

        bool playerConfirmed = PlayerPlacementConfirmed || effectivePhase != GamePhase.Placement;
        bool aiConfirmed = AiPlacementConfirmed || effectivePhase != GamePhase.Placement || opponentFleet.AllShipsPlaced;

        if (effectivePhase != GamePhase.Placement && (!playerFleet.AllShipsPlaced || !opponentFleet.AllShipsPlaced))
        {
            throw new InvalidDataException("Saved match in attack or finished phase has unplaced ships.");
        }

        PlacementManager playerPlacement = new(board.PlayerHalf, playerFleet);
        PlacementManager aiPlacement = new(board.OpponentHalf, opponentFleet);

        try
        {
            playerPlacement.RestoreConfirmedState(playerConfirmed);
            aiPlacement.RestoreConfirmedState(aiConfirmed);
        }
        catch (InvalidOperationException ex)
        {
            throw new InvalidDataException($"Saved placement confirmation state is invalid: {ex.Message}", ex);
        }

        GameController controller = new(game, playerPlacement, aiPlacement);
        controller.AiKnowledge.RestoreFromBoard(board.PlayerHalf, playerFleet);

        Dictionary<string, bool> abilities = SpecialAbilitiesState != null
            ? new Dictionary<string, bool>(SpecialAbilitiesState)
            : new Dictionary<string, bool>();

        string summary = string.IsNullOrWhiteSpace(Summary) ? BuildSummary(game) : Summary;

        return new LoadedGameState(
            game,
            controller,
            playerPlacement,
            aiPlacement,
            playerConfirmed,
            aiConfirmed,
            abilities,
            SavedAt,
            summary);
    }

    private static void RestoreFleetShips(
        BoardHalf half,
        Fleet fleet,
        List<SavedShipData>? savedShips,
        string ownerLabel)
    {
        if (savedShips == null || savedShips.Count != fleet.TotalShips)
        {
            throw new InvalidDataException($"Saved {ownerLabel} fleet does not match configured ship count.");
        }

        List<Ship> remainingTargetShips = fleet.Ships.ToList();

        foreach (SavedShipData savedShip in savedShips)
        {
            if (savedShip == null || string.IsNullOrWhiteSpace(savedShip.TypeName))
            {
                throw new InvalidDataException($"Saved {ownerLabel} ship entry is missing type information.");
            }

            if (!Enum.IsDefined(savedShip.Orientation))
            {
                throw new InvalidDataException($"Saved {ownerLabel} ship '{savedShip.TypeName}' has an invalid orientation.");
            }

            int matchIndex = remainingTargetShips.FindIndex(s =>
                s.Type.Name.Equals(savedShip.TypeName, StringComparison.OrdinalIgnoreCase) &&
                s.Type.IsQuadrant == savedShip.IsQuadrant &&
                s.Type.Length == savedShip.Length);

            if (matchIndex < 0)
            {
                throw new InvalidDataException($"Saved {ownerLabel} ship '{savedShip.TypeName}' does not match fleet configuration.");
            }

            Ship targetShip = remainingTargetShips[matchIndex];
            remainingTargetShips.RemoveAt(matchIndex);

            if (!savedShip.IsPlaced)
            {
                if (savedShip.HitCount != 0 || savedShip.IsSunk)
                {
                    throw new InvalidDataException($"Unplaced {ownerLabel} ship '{savedShip.TypeName}' cannot have hits.");
                }

                if (targetShip.Orientation != savedShip.Orientation)
                {
                    targetShip.Rotate();
                }

                continue;
            }

            if (!PlacementValidator.IsValidPlacement(half, targetShip, savedShip.StartX, savedShip.StartY, savedShip.Orientation))
            {
                throw new InvalidDataException(
                    $"Saved {ownerLabel} ship '{savedShip.TypeName}' at ({savedShip.StartX}, {savedShip.StartY}) is out of bounds or overlapping.");
            }

            if (!PlacementValidator.TryPlaceShip(half, targetShip, savedShip.StartX, savedShip.StartY, savedShip.Orientation))
            {
                throw new InvalidDataException(
                    $"Failed to restore {ownerLabel} ship '{savedShip.TypeName}' placement.");
            }

            int restoredHits = savedShip.IsSunk ? targetShip.Type.TileCount : savedShip.HitCount;
            try
            {
                targetShip.RestoreHitCount(restoredHits);
            }
            catch (ArgumentOutOfRangeException ex)
            {
                throw new InvalidDataException(
                    $"Saved {ownerLabel} ship '{savedShip.TypeName}' has an invalid hit count.",
                    ex);
            }
        }
    }

    private static void RestoreHalfTiles(
        BoardHalf half,
        List<SavedTileData>? savedTiles,
        string halfLabel)
    {
        int expectedCount = half.Width * half.Height;
        if (savedTiles == null || savedTiles.Count != expectedCount)
        {
            throw new InvalidDataException($"Saved {halfLabel} board tiles are incomplete or missing.");
        }

        bool[,] seen = new bool[half.Width, half.Height];

        foreach (SavedTileData savedTile in savedTiles)
        {
            if (savedTile == null || !half.IsWithinBounds(savedTile.X, savedTile.Y))
            {
                throw new InvalidDataException($"Saved {halfLabel} tile coordinates are out of bounds.");
            }

            if (seen[savedTile.X, savedTile.Y])
            {
                throw new InvalidDataException($"Duplicate saved {halfLabel} tile at ({savedTile.X}, {savedTile.Y}).");
            }

            if (!Enum.IsDefined(savedTile.State))
            {
                throw new InvalidDataException($"Invalid tile state at ({savedTile.X}, {savedTile.Y}).");
            }

            seen[savedTile.X, savedTile.Y] = true;
            Tile tile = half.GetTile(savedTile.X, savedTile.Y);
            tile.RestoreState(savedTile.State);
        }
    }

    private static string BuildSummary(Game game)
    {
        return game.CurrentPhase switch
        {
            GamePhase.Placement => "Placement Phase",
            GamePhase.Attack => $"Attack Phase – Round {Math.Max(1, game.CurrentRound)}",
            GamePhase.Finished => game.Winner == BoardSide.Player
                ? $"Finished – Victory (Round {game.CurrentRound})"
                : $"Finished – Defeat (Round {game.CurrentRound})",
            _ => game.CurrentPhase.ToString()
        };
    }

    private static List<SavedTileData> CaptureHalfTiles(BoardHalf half)
    {
        List<SavedTileData> tiles = new(half.Width * half.Height);
        for (int y = 0; y < half.Height; y++)
        {
            for (int x = 0; x < half.Width; x++)
            {
                Tile tile = half.GetTile(x, y);
                tiles.Add(new SavedTileData
                {
                    X = tile.X,
                    Y = tile.Y,
                    State = tile.State
                });
            }
        }

        return tiles;
    }

    private static List<SavedShipData> CaptureFleetShips(Fleet fleet)
    {
        return fleet.Ships.Select(ship => new SavedShipData
        {
            TypeName = ship.Type.Name,
            Length = ship.Type.Length,
            IsQuadrant = ship.Type.IsQuadrant,
            IsPlaced = ship.IsPlaced,
            StartX = ship.StartX,
            StartY = ship.StartY,
            Orientation = ship.Orientation,
            HitCount = ship.HitCount,
            IsSunk = ship.IsSunk(),
            OccupiedTiles = ship.OccupiedTiles
                .Select(tile => new SavedTileData
                {
                    X = tile.X,
                    Y = tile.Y,
                    State = tile.State
                })
                .ToList()
        }).ToList();
    }
}

/// <summary>
/// Serializable state of a single board tile.
/// </summary>
public class SavedTileData
{
    public int X { get; set; }
    public int Y { get; set; }
    public TileState State { get; set; }
}

/// <summary>
/// Serializable placement and hit state of a single ship.
/// </summary>
public class SavedShipData
{
    public string TypeName { get; set; } = string.Empty;
    public int Length { get; set; }
    public bool IsQuadrant { get; set; }
    public bool IsPlaced { get; set; }
    public int StartX { get; set; }
    public int StartY { get; set; }
    public Orientation Orientation { get; set; }
    public int HitCount { get; set; }
    public bool IsSunk { get; set; }
    public List<SavedTileData> OccupiedTiles { get; set; } = new();
}
