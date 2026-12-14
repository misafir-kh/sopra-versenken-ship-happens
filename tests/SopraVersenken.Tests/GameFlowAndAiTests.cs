using System.Collections.Generic;
using SopraVersenken.Config;
using SopraVersenken.Logic;
using SopraVersenken.Model;
using Xunit;

namespace SopraVersenken.Tests;

public class GameFlowAndAiTests
{
    private static (Game Game, PlacementManager PlayerPlacement, PlacementManager AiPlacement) CreateStandardMatch()
    {
        GameConfig config = new()
        {
            ServerUrl = "wss://exia.informatik.uni-ulm.de/lightning/ws",
            BoardHalfWidth = 6,
            BoardHalfHeight = 5,
            LightningEnabled = false,
            LightningStartRound = 4,
            Ships = new List<ShipConfig>
            {
                new() { Name = "Fregatte", Length = 2, Amount = 1 }
            }
        };

        Board board = new(config);
        Fleet playerFleet = Fleet.FromConfig(BoardSide.Player, config);
        Fleet opponentFleet = Fleet.FromConfig(BoardSide.Opponent, config);

        PlacementManager playerPlacement = new(board.PlayerHalf, playerFleet);
        PlacementManager aiPlacement = new(board.OpponentHalf, opponentFleet);

        Assert.True(playerPlacement.PlaceShip(playerFleet.Ships[0], 2, 2, Orientation.Horizontal));
        Assert.True(aiPlacement.PlaceShip(opponentFleet.Ships[0], 1, 1, Orientation.Horizontal));
        playerPlacement.ConfirmPlacement();
        aiPlacement.ConfirmPlacement();

        Game game = new(config, board, playerFleet, opponentFleet);
        game.StartAttackPhase(BoardSide.Player);
        return (game, playerPlacement, aiPlacement);
    }

    [Fact]
    public void TurnFlow_HitGrantsExtraTurn_AndBothMissesAdvanceRound()
    {
        (Game game, PlacementManager playerPlacement, PlacementManager aiPlacement) = CreateStandardMatch();
        GameController controller = new(game, playerPlacement, aiPlacement);

        TurnTransitionResult? playerHit = controller.HandlePlayerAttack(1, 1);
        Assert.NotNull(playerHit);
        Assert.True(playerHit!.GrantsExtraTurn);
        Assert.Equal(BoardSide.Player, game.CurrentAttacker);
        Assert.Equal(1, game.CurrentRound);

        TurnTransitionResult? playerMiss = controller.HandlePlayerAttack(0, 0);
        Assert.NotNull(playerMiss);
        Assert.False(playerMiss!.GrantsExtraTurn);
        Assert.False(playerMiss.RoundAdvanced);
        Assert.Equal(BoardSide.Opponent, game.CurrentAttacker);
        Assert.Equal(1, game.CurrentRound);

        TurnTransitionResult? aiMiss = controller.ExecuteAiAttack(0, 0);
        Assert.NotNull(aiMiss);
        Assert.True(aiMiss!.RoundAdvanced);
        Assert.Equal(BoardSide.Player, game.CurrentAttacker);
        Assert.Equal(2, game.CurrentRound);
    }

    [Fact]
    public void AiController_AfterRecordingHit_TargetsOrthogonalNeighborWithoutCheating()
    {
        (Game game, PlacementManager playerPlacement, PlacementManager aiPlacement) = CreateStandardMatch();
        GameController controller = new(game, playerPlacement, aiPlacement);
        controller.AiKnowledge.SetFirstParty(BoardSide.Opponent);

        controller.AiKnowledge.RecordAttack(2, 2, isHit: true, isSunk: false);

        (int nextX, int nextY) = controller.AiController.SelectTarget(controller.AiKnowledge);

        var expectedNeighbors = new HashSet<(int, int)> { (2, 1), (3, 2), (2, 3), (1, 2) };
        Assert.Contains((nextX, nextY), expectedNeighbors);
    }
}
