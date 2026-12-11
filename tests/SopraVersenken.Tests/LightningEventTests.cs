using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using SopraVersenken.Config;
using SopraVersenken.Logic;
using SopraVersenken.Model;
using SopraVersenken.Network;
using Xunit;

namespace SopraVersenken.Tests;

public class LightningEventTests
{
    private sealed class MockServerCommunication : IServerCommunication
    {
        private readonly Queue<string> _responses;
        private readonly Exception? _connectException;

        public List<string> SentMessages { get; } = new();
        public bool IsConnected { get; private set; }
        public bool WasDisconnected { get; private set; }

        public MockServerCommunication(IEnumerable<string>? responses = null, Exception? connectException = null)
        {
            _responses = new Queue<string>(responses ?? Array.Empty<string>());
            _connectException = connectException;
        }

        public Task ConnectAsync(Uri serverUri, CancellationToken cancellationToken = default)
        {
            if (_connectException != null)
            {
                throw _connectException;
            }

            IsConnected = true;
            return Task.CompletedTask;
        }

        public Task SendRequestAsync(string messageJson, CancellationToken cancellationToken = default)
        {
            SentMessages.Add(messageJson);
            return Task.CompletedTask;
        }

        public Task<string> ReceiveResponseAsync(CancellationToken cancellationToken = default)
        {
            if (_responses.Count == 0)
            {
                throw new InvalidOperationException("No mock responses queued.");
            }

            return Task.FromResult(_responses.Dequeue());
        }

        public Task DisconnectAsync(CancellationToken cancellationToken = default)
        {
            IsConnected = false;
            WasDisconnected = true;
            return Task.CompletedTask;
        }

        public void Dispose() => IsConnected = false;

        public ValueTask DisposeAsync()
        {
            IsConnected = false;
            return ValueTask.CompletedTask;
        }
    }

    private static (Game Game, PlacementManager PlayerPlacement, PlacementManager AiPlacement) CreateLightningMatch(int startRound = 1)
    {
        GameConfig config = new()
        {
            ServerUrl = "wss://exia.informatik.uni-ulm.de/lightning/ws",
            BoardHalfWidth = 6,
            BoardHalfHeight = 5,
            LightningEnabled = true,
            LightningStartRound = startRound,
            Ships = new List<ShipConfig>
            {
                new() { Name = "Kreuzer", Length = 3, Amount = 1 }
            }
        };

        Board board = new(config);
        Fleet playerFleet = Fleet.FromConfig(BoardSide.Player, config);
        Fleet opponentFleet = Fleet.FromConfig(BoardSide.Opponent, config);

        PlacementManager playerPlacement = new(board.PlayerHalf, playerFleet);
        PlacementManager aiPlacement = new(board.OpponentHalf, opponentFleet);

        Assert.True(playerPlacement.PlaceShip(playerFleet.Ships[0], 1, 2, Orientation.Horizontal));
        Assert.True(aiPlacement.PlaceShip(opponentFleet.Ships[0], 2, 2, Orientation.Horizontal));
        playerPlacement.ConfirmPlacement();
        aiPlacement.ConfirmPlacement();

        Game game = new(config, board, playerFleet, opponentFleet);
        game.StartAttackPhase(BoardSide.Player);
        return (game, playerPlacement, aiPlacement);
    }

    [Fact]
    public async Task ProcessRoundStartLightningAsync_LightningStruckAndNoLightning_ExecutesOrthogonalStrikeAndUpdatesStats()
    {
        (Game game, PlacementManager playerPlacement, PlacementManager aiPlacement) = CreateLightningMatch(startRound: 1);

        MockServerCommunication mockClient = new(new[]
        {
            """{"messageType":"LIGHTNING_STRUCK","position":{"x":2,"y":2}}""",
            """{"messageType":"NO_LIGHTNING"}"""
        });

        LightningService service = new(() => mockClient);
        GameController controller = new(game, playerPlacement, aiPlacement, lightningService: service);

        RoundLightningExecutionResult execution = await controller.ProcessRoundStartLightningAsync();

        Assert.Equal(2, mockClient.SentMessages.Count);
        using (JsonDocument reqDoc = JsonDocument.Parse(mockClient.SentMessages[0]))
        {
            Assert.Equal("LIGHTNING_REQUEST", reqDoc.RootElement.GetProperty("messageType").GetString());
            Assert.Equal(6, reqDoc.RootElement.GetProperty("fieldSize").GetProperty("x").GetInt32());
            Assert.Equal(5, reqDoc.RootElement.GetProperty("fieldSize").GetProperty("y").GetInt32());
        }

        Assert.True(mockClient.WasDisconnected);
        Assert.NotNull(execution.PlayerStrikeOutcome);
        Assert.Null(execution.AiStrikeOutcome);
        Assert.Equal(5, execution.PlayerStrikeOutcome!.AffectedTileCount);
        Assert.Equal(1, game.PlayerLightningStrikes);
        Assert.Equal(0, game.AiLightningStrikes);
        Assert.True(game.PlayerFleet.Ships[0].IsSunk());
        Assert.True(execution.IsMatchFinished);
        Assert.Equal(BoardSide.Opponent, execution.Winner);
    }

    [Fact]
    public async Task ProcessRoundStartLightningAsync_WhenConnectionFails_ContinuesMatchWithoutThrowing()
    {
        (Game game, PlacementManager playerPlacement, PlacementManager aiPlacement) = CreateLightningMatch(startRound: 1);
        MockServerCommunication failingClient = new(connectException: new InvalidOperationException("Server unreachable"));
        LightningService service = new(() => failingClient);
        GameController controller = new(game, playerPlacement, aiPlacement, lightningService: service);

        RoundLightningExecutionResult execution = await controller.ProcessRoundStartLightningAsync();

        Assert.True(execution.ServerResult.WasAttempted);
        Assert.True(execution.ServerResult.ConnectionFailed);
        Assert.False(execution.HasAnyStrike);
        Assert.False(execution.IsMatchFinished);
        Assert.Equal(0, game.PlayerLightningStrikes);
        Assert.Equal(0, game.AiLightningStrikes);
    }

    [Fact]
    public void ExecuteLightningStrike_OnAlreadyAttackedShipTile_DoesNotIncrementHitCountTwice()
    {
        (Game game, _, _) = CreateLightningMatch(startRound: 1);
        AttackManager attackManager = new(game.Board, game.PlayerFleet, game.OpponentFleet);
        Ship opponentShip = game.OpponentFleet.Ships[0];

        attackManager.ExecuteAttack(BoardSide.Player, x: 2, y: 2);
        Assert.Equal(1, opponentShip.HitCount);

        MultiAttackOutcome outcome = attackManager.ExecuteLightningStrike(BoardSide.Opponent, targetX: 2, targetY: 1);

        Assert.Equal(1, outcome.HitCount);
        Assert.Equal(0, outcome.NewlyDamagedTileCount);
        Assert.Equal(1, opponentShip.HitCount);
        Assert.False(opponentShip.IsSunk());
    }
}
