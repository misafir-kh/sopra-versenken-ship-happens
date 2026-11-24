using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SopraVersenken.Config;

/// <summary>
/// Loads and parses the JSON game configuration file from a fixed relative path.
/// </summary>
public class ConfigManager
{
    private const string DefaultConfigFileName = "config.json";
    private readonly string _configFilePath;
    private GameConfig? _config;

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigManager"/> class.
    /// </summary>
    /// <param name="configFilePath">Optional explicit path to the configuration file.</param>
    public ConfigManager(string? configFilePath = null)
    {
        _configFilePath = configFilePath ?? ResolveDefaultConfigPath();
    }

    /// <summary>
    /// Reads and parses the configuration file from disk.
    /// </summary>
    /// <returns>The parsed <see cref="GameConfig"/> instance.</returns>
    /// <exception cref="FileNotFoundException">Thrown when the configuration file does not exist.</exception>
    /// <exception cref="JsonException">Thrown when the file contains invalid JSON.</exception>
    public GameConfig LoadConfig()
    {
        if (!File.Exists(_configFilePath))
        {
            throw new FileNotFoundException($"Configuration file not found at '{_configFilePath}'.", _configFilePath);
        }

        string jsonContent = File.ReadAllText(_configFilePath);
        JsonSerializerOptions options = new()
        {
            PropertyNameCaseInsensitive = true
        };

        RawConfigDto? dto = JsonSerializer.Deserialize<RawConfigDto>(jsonContent, options);
        if (dto == null)
        {
            throw new JsonException("Configuration file deserialized to null.");
        }

        _config = MapToGameConfig(dto);
        return _config;
    }

    /// <summary>
    /// Returns the currently loaded game configuration, loading it first if necessary.
    /// </summary>
    /// <returns>The active <see cref="GameConfig"/>.</returns>
    public GameConfig GetConfig()
    {
        return _config ?? LoadConfig();
    }

    /// <summary>
    /// Resolves the relative path to <c>config.json</c> in the working directory or executable directory.
    /// </summary>
    /// <returns>The resolved file path to the configuration file.</returns>
    private static string ResolveDefaultConfigPath()
    {
        string workingDirPath = Path.Combine(Directory.GetCurrentDirectory(), DefaultConfigFileName);
        if (File.Exists(workingDirPath))
        {
            return workingDirPath;
        }

        return Path.Combine(AppContext.BaseDirectory, DefaultConfigFileName);
    }

    /// <summary>
    /// Maps the deserialized JSON data transfer object into a <see cref="GameConfig"/> model.
    /// </summary>
    /// <param name="dto">The raw configuration data transfer object.</param>
    /// <returns>A populated <see cref="GameConfig"/> instance.</returns>
    private static GameConfig MapToGameConfig(RawConfigDto dto)
    {
        List<ShipConfig> ships = new();
        if (dto.Ships != null)
        {
            foreach (RawShipDto rawShip in dto.Ships)
            {
                ships.Add(new ShipConfig
                {
                    Name = rawShip.Type ?? string.Empty,
                    Length = rawShip.Length,
                    Amount = rawShip.Amount
                });
            }
        }

        return new GameConfig
        {
            ServerUrl = dto.Server?.Url ?? string.Empty,
            BoardHalfWidth = dto.Board?.X ?? 0,
            BoardHalfHeight = dto.Board?.Y ?? 0,
            LightningEnabled = dto.LightningEvent?.Enabled ?? false,
            LightningStartRound = dto.LightningEvent?.StartRound ?? 1,
            Ships = ships
        };
    }

    private sealed class RawConfigDto
    {
        [JsonPropertyName("server")]
        public RawServerDto? Server { get; set; }

        [JsonPropertyName("board")]
        public RawBoardDto? Board { get; set; }

        [JsonPropertyName("ships")]
        public List<RawShipDto>? Ships { get; set; }

        [JsonPropertyName("lightningEvent")]
        public RawLightningDto? LightningEvent { get; set; }
    }

    private sealed class RawServerDto
    {
        [JsonPropertyName("url")]
        public string? Url { get; set; }
    }

    private sealed class RawBoardDto
    {
        [JsonPropertyName("x")]
        public int X { get; set; }

        [JsonPropertyName("y")]
        public int Y { get; set; }
    }

    private sealed class RawShipDto
    {
        [JsonPropertyName("type")]
        public string? Type { get; set; }

        [JsonPropertyName("length")]
        public int Length { get; set; }

        [JsonPropertyName("amount")]
        public int Amount { get; set; }
    }

    private sealed class RawLightningDto
    {
        [JsonPropertyName("enabled")]
        public bool Enabled { get; set; }

        [JsonPropertyName("startRound")]
        public int StartRound { get; set; }
    }
}
