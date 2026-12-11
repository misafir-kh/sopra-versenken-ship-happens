using System;
using System.Collections.Generic;
using System.IO;
using SopraVersenken.Config;
using SopraVersenken.Logic;
using SopraVersenken.Model;
using SopraVersenken.Persistence;
using Xunit;

namespace SopraVersenken.Tests;

public class SaveManagerTests : IDisposable
{
    private readonly string _tempDir;

    public SaveManagerTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"sopra_save_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    private static GameConfig CreateTestConfig() => new()
    {
        ServerUrl = "wss://exia.informatik.uni-ulm.de/lightning/ws",
        BoardHalfWidth = 8,
        BoardHalfHeight = 4,
        LightningEnabled = true,
        LightningStartRound = 3,
        Ships = new List<ShipConfig>
        {
            new() { Name = "Fregatte", Length = 2, Amount = 1 },
            new() { Name = "Ruderboot", Length = 1, Amount = 1 }
        }
    };

    private static (Game Game, PlacementManager PlayerPlacement, PlacementManager AiPlacement) CreatePreparedMatch(GameConfig config)
    {
        Board board = new(config);
        Fleet playerFleet = Fleet.FromConfig(BoardSide.Player, config);
        Fleet opponentFleet = Fleet.FromConfig(BoardSide.Opponent, config);

        PlacementManager playerPlacement = new(board.PlayerHalf, playerFleet);
        PlacementManager aiPlacement = new(board.OpponentHalf, opponentFleet);

        Assert.True(playerPlacement.PlaceShip(playerFleet.Ships[0], 0, 0, Orientation.Horizontal));
        Assert.True(playerPlacement.PlaceShip(playerFleet.Ships[1], 4, 2, Orientation.Horizontal));

        Assert.True(aiPlacement.PlaceShip(opponentFleet.Ships[0], 1, 1, Orientation.Vertical));
        Assert.True(aiPlacement.PlaceShip(opponentFleet.Ships[1], 6, 3, Orientation.Horizontal));

        Game game = new(config, board, playerFleet, opponentFleet);
        return (game, playerPlacement, aiPlacement);
    }

    [Fact]
    public void SaveAndLoadGame_ActiveAttackMatch_RestoresCompleteMatchStateAndAiKnowledge()
    {
        GameConfig config = CreateTestConfig();
        (Game game, PlacementManager playerPlacement, PlacementManager aiPlacement) = CreatePreparedMatch(config);
        playerPlacement.ConfirmPlacement();
        aiPlacement.ConfirmPlacement();
        game.StartAttackPhase(BoardSide.Player);

        GameController controller = new(game, playerPlacement, aiPlacement);
        TurnTransitionResult? hitResult = controller.HandlePlayerAttack(1, 1);
        Assert.NotNull(hitResult);
        Assert.True(hitResult!.GrantsExtraTurn);

        game.PlayerLightningStrikes = 2;
        game.AiLightningStrikes = 1;

        SaveManager manager = new(_tempDir);
        manager.SaveGame(
            slotNumber: 1,
            game,
            playerPlacementConfirmed: true,
            aiPlacementConfirmed: true,
            previewPngBytes: new byte[] { 137, 80, 78, 71 },
            specialAbilitiesState: new Dictionary<string, bool> { ["QuadrantUsed"] = true });

        LoadedGameState loaded = manager.LoadGame(1);

        Assert.Equal(8, loaded.Game.Board.HalfWidth);
        Assert.Equal(4, loaded.Game.Board.HalfHeight);
        Assert.Equal(GamePhase.Attack, loaded.Game.CurrentPhase);
        Assert.Equal(1, loaded.Game.CurrentRound);
        Assert.Equal(BoardSide.Player, loaded.Game.FirstParty);
        Assert.Equal(BoardSide.Player, loaded.Game.CurrentAttacker);
        Assert.Equal(TileState.Hit, loaded.Game.Board.OpponentHalf.GetTile(1, 1).State);
        Assert.Equal(TileState.Occupied, loaded.Game.Board.OpponentHalf.GetTile(1, 2).State);
        Assert.Equal(1, loaded.Game.OpponentFleet.Ships[0].HitCount);
        Assert.Equal(2, loaded.Game.PlayerLightningStrikes);
        Assert.Equal(1, loaded.Game.AiLightningStrikes);
        Assert.True(loaded.SpecialAbilitiesState["QuadrantUsed"]);
        Assert.True(loaded.PlayerPlacementConfirmed);
        Assert.True(loaded.AiPlacementConfirmed);
        Assert.Equal(KnownTileState.Unknown, loaded.Controller.AiKnowledge.GetTileState(0, 0));
    }

    [Fact]
    public void SaveAndLoadGame_PlacementPhase_RestoresPartialPlacementState()
    {
        GameConfig config = CreateTestConfig();
        Board board = new(config);
        Fleet playerFleet = Fleet.FromConfig(BoardSide.Player, config);
        Fleet opponentFleet = Fleet.FromConfig(BoardSide.Opponent, config);

        PlacementManager playerPlacement = new(board.PlayerHalf, playerFleet);
        PlacementManager aiPlacement = new(board.OpponentHalf, opponentFleet);

        Assert.True(playerPlacement.PlaceShip(playerFleet.Ships[0], 2, 1, Orientation.Vertical));
        Assert.True(aiPlacement.PlaceShip(opponentFleet.Ships[0], 0, 0, Orientation.Horizontal));
        Assert.True(aiPlacement.PlaceShip(opponentFleet.Ships[1], 5, 2, Orientation.Horizontal));
        aiPlacement.ConfirmPlacement();

        Game game = new(config, board, playerFleet, opponentFleet);
        SaveManager manager = new(_tempDir);
        manager.SaveGame(2, game, playerPlacementConfirmed: false, aiPlacementConfirmed: true);

        LoadedGameState loaded = manager.LoadGame(2);

        Assert.Equal(GamePhase.Placement, loaded.Game.CurrentPhase);
        Assert.False(loaded.PlayerPlacementConfirmed);
        Assert.True(loaded.AiPlacementConfirmed);
        Assert.True(loaded.Game.PlayerFleet.Ships[0].IsPlaced);
        Assert.False(loaded.Game.PlayerFleet.Ships[1].IsPlaced);
    }

    [Fact]
    public void DeleteAndLoad_OccupiedMissingOrCorruptedSlots_HandlesLifecycleAndErrors()
    {
        GameConfig config = CreateTestConfig();
        (Game game, _, _) = CreatePreparedMatch(config);
        SaveManager manager = new(_tempDir);

        SaveSlot savedSlot = manager.SaveGame(1, game, previewPngBytes: new byte[] { 1, 2, 3, 4 });
        Assert.True(savedSlot.IsOccupied());

        string savesDir = Path.Combine(_tempDir, SaveManager.RelativeSaveDirectory);
        File.WriteAllText(Path.Combine(savesDir, "slot_2.json"), "{ invalid json :::");

        SaveSlot deletedSlot = manager.DeleteSave(1);

        Assert.False(deletedSlot.IsOccupied());
        Assert.False(File.Exists(savedSlot.FullPath));
        Assert.Throws<FileNotFoundException>(() => manager.LoadGame(1));
        Assert.Throws<InvalidDataException>(() => manager.LoadGame(2));
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
