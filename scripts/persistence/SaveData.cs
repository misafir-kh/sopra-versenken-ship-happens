using System;
using System.Collections.Generic;
using System.Linq;
using SopraVersenken.Config;
using SopraVersenken.Model;

namespace SopraVersenken.Persistence;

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
