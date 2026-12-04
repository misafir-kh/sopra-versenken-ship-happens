using System;
using System.IO;
using SopraVersenken.Config;
using Xunit;

namespace SopraVersenken.Tests;

public class ConfigManagerTests : IDisposable
{
    private readonly string _tempDir;

    public ConfigManagerTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), $"sopra_config_tests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(_tempDir);
    }

    [Fact]
    public void LoadConfig_ValidJsonFile_LoadsConfiguredValues()
    {
        // Arrange
        string configPath = Path.Combine(_tempDir, "valid_config.json");
        string json = """
        {
          "server": { "url": "wss://example.uni-ulm.de/lightning/ws" },
          "board": { "x": 8, "y": 4 },
          "ships": [
            { "type": "Ruderboot", "length": 1, "amount": 2 },
            { "type": "Fregatte", "length": 2, "amount": 1 }
          ],
          "lightningEvent": { "enabled": true, "startRound": 3 }
        }
        """;
        File.WriteAllText(configPath, json);
        ConfigManager manager = new(configPath);

        // Act
        GameConfig config = manager.LoadConfig();

        // Assert
        Assert.False(manager.IsUsingDefaultConfig);
        Assert.Equal("wss://example.uni-ulm.de/lightning/ws", config.ServerUrl);
        Assert.Equal(8, config.BoardHalfWidth);
        Assert.Equal(4, config.BoardHalfHeight);
        Assert.True(config.LightningEnabled);
        Assert.Equal(3, config.LightningStartRound);
        Assert.Equal(2, config.Ships.Count);
        Assert.Equal("Ruderboot", config.Ships[0].Name);
        Assert.Equal(2, config.Ships[0].Amount);
    }

    [Fact]
    public void LoadConfig_InvalidJsonValues_FallsBackToDefaultConfig()
    {
        // Arrange: negative board width and invalid server protocol
        string configPath = Path.Combine(_tempDir, "invalid_config.json");
        string invalidJson = """
        {
          "server": { "url": "http://invalid-protocol.example.org" },
          "board": { "x": -5, "y": 0 },
          "ships": [],
          "lightningEvent": { "enabled": true, "startRound": 0 }
        }
        """;
        File.WriteAllText(configPath, invalidJson);
        ConfigManager manager = new(configPath);

        // Act
        GameConfig config = manager.LoadConfig();

        // Assert
        Assert.True(manager.IsUsingDefaultConfig);
        Assert.Equal(10, config.BoardHalfWidth);
        Assert.Equal(5, config.BoardHalfHeight);
        Assert.NotEmpty(config.Ships);
    }

    public void Dispose()
    {
        if (Directory.Exists(_tempDir))
        {
            Directory.Delete(_tempDir, recursive: true);
        }
    }
}
