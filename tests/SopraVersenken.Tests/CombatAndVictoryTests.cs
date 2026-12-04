using System.Collections.Generic;
using SopraVersenken.Config;
using SopraVersenken.Logic;
using SopraVersenken.Model;
using Xunit;

namespace SopraVersenken.Tests;

public class CombatAndVictoryTests
{
    private static (Game Game, AttackManager AttackManager, Ship PlayerShip, Ship OpponentShip) CreateTwoShipMatch()
    {
        GameConfig config = new()
        {
            ServerUrl = "wss://exia.informatik.uni-ulm.de/lightning/ws",
            BoardHalfWidth = 10,
            BoardHalfHeight = 5,
            LightningEnabled = false,
            LightningStartRound = 4,
            Ships = new List<ShipConfig>
            {
                new() { Name = "Fregatte", Length = 2, Amount = 1 }
            }
        };

        Board board = new(config);
        Ship playerShip = new(ShipType.FromConfig(config.Ships[0]));
        Ship opponentShip = new(ShipType.FromConfig(config.Ships[0]));

        Assert.True(PlacementValidator.TryPlaceShip(board.PlayerHalf, playerShip, 0, 0, Orientation.Horizontal));
        Assert.True(PlacementValidator.TryPlaceShip(board.OpponentHalf, opponentShip, 3, 2, Orientation.Horizontal));

        Fleet playerFleet = new(BoardSide.Player, new[] { playerShip });
        Fleet opponentFleet = new(BoardSide.Opponent, new[] { opponentShip });
        Game game = new(config, board, playerFleet, opponentFleet);
        game.StartAttackPhase(BoardSide.Player);

        AttackManager attackManager = new(board, playerFleet, opponentFleet);
        return (game, attackManager, playerShip, opponentShip);
    }

    [Fact]
    public void ExecuteAttack_OnEmptyWaterTile_RegistersMiss()
    {
        // Arrange
        (Game game, AttackManager attackManager, _, _) = CreateTwoShipMatch();

        // Act
        AttackOutcome outcome = attackManager.ExecuteAttack(BoardSide.Player, x: 0, y: 0);

        // Assert
        Assert.False(outcome.IsHit);
        Assert.False(outcome.IsShipSunk);
        Assert.Equal(TileState.Miss, game.Board.OpponentHalf.GetTile(0, 0).State);
    }

    [Fact]
    public void ExecuteAttack_FirstHitOnMultiTileShip_RegistersHitWithoutSinking()
    {
        // Arrange: opponent ship occupies (3, 2) and (4, 2)
        (Game game, AttackManager attackManager, _, Ship opponentShip) = CreateTwoShipMatch();

        // Act
        AttackOutcome outcome = attackManager.ExecuteAttack(BoardSide.Player, x: 3, y: 2);

        // Assert
        Assert.True(outcome.IsHit);
        Assert.False(outcome.IsShipSunk);
        Assert.Equal(1, opponentShip.HitCount);
        Assert.False(opponentShip.IsSunk());
        Assert.Equal(TileState.Hit, game.Board.OpponentHalf.GetTile(3, 2).State);
    }

    [Fact]
    public void ExecuteAttack_FinalHitOnRemainingShipTile_SinksShipCompletely()
    {
        // Arrange: opponent ship occupies (3, 2) and (4, 2)
        (_, AttackManager attackManager, _, Ship opponentShip) = CreateTwoShipMatch();
        attackManager.ExecuteAttack(BoardSide.Player, x: 3, y: 2);

        // Act
        AttackOutcome finalOutcome = attackManager.ExecuteAttack(BoardSide.Player, x: 4, y: 2);

        // Assert
        Assert.True(finalOutcome.IsHit);
        Assert.True(finalOutcome.IsShipSunk);
        Assert.True(finalOutcome.IsNewlySunk);
        Assert.True(opponentShip.IsSunk());
    }

    [Fact]
    public void EvaluateAndFinishIfVictory_AllOpponentShipsSunk_DeclaresPlayerWinnerAndLocksMatch()
    {
        // Arrange
        (Game game, AttackManager attackManager, _, _) = CreateTwoShipMatch();
        VictoryChecker victoryChecker = new();

        attackManager.ExecuteAttack(BoardSide.Player, x: 3, y: 2);
        Assert.False(victoryChecker.CheckVictory(game));

        attackManager.ExecuteAttack(BoardSide.Player, x: 4, y: 2);

        // Act
        bool matchFinished = victoryChecker.EvaluateAndFinishIfVictory(game);

        // Assert
        Assert.True(matchFinished);
        Assert.True(game.IsFinished);
        Assert.Equal(GamePhase.Finished, game.CurrentPhase);
        Assert.Equal(BoardSide.Player, game.Winner);
        Assert.False(victoryChecker.CanExecuteAttack(game));
    }
}
