using System.Collections.Generic;
using SopraVersenken.Config;
using SopraVersenken.Logic;
using SopraVersenken.Model;
using Xunit;

namespace SopraVersenken.Tests;

public class QuadrantShipTests
{
    private static (Game Game, PlacementManager PlayerPlacement, PlacementManager AiPlacement) CreateQuadrantMatch(
        int width = 10,
        int height = 6,
        int playerStartX = 2,
        int playerStartY = 1,
        int aiStartX = 4,
        int aiStartY = 2)
    {
        GameConfig config = new()
        {
            ServerUrl = "wss://exia.informatik.uni-ulm.de/lightning/ws",
            BoardHalfWidth = width,
            BoardHalfHeight = height,
            LightningEnabled = false,
            LightningStartRound = 4,
            Ships = new List<ShipConfig>
            {
                new() { Name = "Quadrant", Length = 2, Amount = 1 },
                new() { Name = "Ruderboot", Length = 1, Amount = 1 }
            }
        };

        Board board = new(config);
        Fleet playerFleet = Fleet.FromConfig(BoardSide.Player, config);
        Fleet opponentFleet = Fleet.FromConfig(BoardSide.Opponent, config);

        PlacementManager playerPlacement = new(board.PlayerHalf, playerFleet);
        PlacementManager aiPlacement = new(board.OpponentHalf, opponentFleet);

        Assert.True(playerPlacement.PlaceShip(playerFleet.Ships[0], playerStartX, playerStartY, Orientation.Horizontal));
        Assert.True(playerPlacement.PlaceShip(playerFleet.Ships[1], 0, height - 1, Orientation.Horizontal));

        Assert.True(aiPlacement.PlaceShip(opponentFleet.Ships[0], aiStartX, aiStartY, Orientation.Horizontal));
        Assert.True(aiPlacement.PlaceShip(opponentFleet.Ships[1], width - 1, height - 1, Orientation.Horizontal));

        playerPlacement.ConfirmPlacement();
        aiPlacement.ConfirmPlacement();

        Game game = new(config, board, playerFleet, opponentFleet);
        game.StartAttackPhase(BoardSide.Player);
        return (game, playerPlacement, aiPlacement);
    }

    [Fact]
    public void HandlePlayerAttack_SinkingOpponentQuadrantShip_AttacksOnlyFourOuterDiagonalCorners()
    {
        (Game game, PlacementManager playerPlacement, PlacementManager aiPlacement) = CreateQuadrantMatch(
            width: 10,
            height: 6,
            playerStartX: 2,
            playerStartY: 1,
            aiStartX: 4,
            aiStartY: 2);

        GameController controller = new(game, playerPlacement, aiPlacement);

        TurnTransitionResult? preAttack = controller.HandlePlayerAttack(3, 1);
        Assert.NotNull(preAttack);
        Assert.Equal(TileState.Miss, game.Board.OpponentHalf.GetTile(3, 1).State);

        game.SetCurrentAttacker(BoardSide.Player);

        Assert.False(controller.HandlePlayerAttack(4, 2)!.Outcome.IsShipSunk);
        Assert.False(controller.HandlePlayerAttack(5, 2)!.Outcome.IsShipSunk);
        Assert.False(controller.HandlePlayerAttack(4, 3)!.Outcome.IsShipSunk);

        TurnTransitionResult? sinkingResult = controller.HandlePlayerAttack(5, 3);

        Assert.NotNull(sinkingResult);
        Assert.True(sinkingResult!.Outcome.IsShipSunk);
        Assert.NotNull(sinkingResult.SpecialAbilityOutcome);
        Assert.Equal(4, sinkingResult.SpecialAbilityOutcome!.AffectedTileCount);

        Assert.True(game.Board.OpponentHalf.GetTile(3, 1).IsAttacked);
        Assert.True(game.Board.OpponentHalf.GetTile(6, 1).IsAttacked);
        Assert.True(game.Board.OpponentHalf.GetTile(6, 4).IsAttacked);
        Assert.True(game.Board.OpponentHalf.GetTile(3, 4).IsAttacked);

        Assert.False(game.Board.OpponentHalf.GetTile(4, 1).IsAttacked);
        Assert.False(game.Board.OpponentHalf.GetTile(3, 2).IsAttacked);
    }

    [Fact]
    public void ExecuteQuadrantSunkSpecialAbility_CornerPlacement_IgnoresOutOfBoundsDiagonalTargets()
    {
        (Game game, _, _) = CreateQuadrantMatch(
            width: 6,
            height: 5,
            playerStartX: 0,
            playerStartY: 0,
            aiStartX: 3,
            aiStartY: 2);

        AttackManager attackManager = new(game.Board, game.PlayerFleet, game.OpponentFleet);
        Ship playerQuadrant = game.PlayerFleet.Ships[0];

        foreach ((int tx, int ty) in new[] { (0, 0), (1, 0), (0, 1), (1, 1) })
        {
            game.Board.PlayerHalf.GetTile(tx, ty).ReceiveAttack();
            playerQuadrant.ReceiveHit();
        }

        MultiAttackOutcome? specialOutcome = attackManager.ExecuteQuadrantSunkSpecialAbility(
            BoardSide.Player,
            playerQuadrant,
            isNewlySunk: true);

        Assert.NotNull(specialOutcome);
        Assert.Equal(1, specialOutcome!.AffectedTileCount);
        Assert.Equal((2, 2), (specialOutcome.TileOutcomes[0].TargetTile.X, specialOutcome.TileOutcomes[0].TargetTile.Y));
    }

    [Fact]
    public void ExecuteQuadrantSunkSpecialAbility_WhenNotNewlySunkOrNonQuadrant_ReturnsNull()
    {
        (Game game, _, _) = CreateQuadrantMatch();
        AttackManager attackManager = new(game.Board, game.PlayerFleet, game.OpponentFleet);
        Ship quadrantShip = game.PlayerFleet.Ships[0];
        Ship rowboat = game.PlayerFleet.Ships[1];

        Assert.Null(attackManager.ExecuteQuadrantSunkSpecialAbility(BoardSide.Player, quadrantShip, isNewlySunk: false));
        Assert.Null(attackManager.ExecuteQuadrantSunkSpecialAbility(BoardSide.Player, rowboat, isNewlySunk: true));
    }
}
