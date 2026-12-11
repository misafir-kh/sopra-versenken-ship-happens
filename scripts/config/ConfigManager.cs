using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SopraVersenken.Config;

/// <summary>
/// Loads, validates, and parses the JSON game configuration file with an automatic fallback to default settings.
/// </summary>
public class ConfigManager
{
    private const string DefaultConfigFileName = "config.json";
    private readonly string _configFilePath;
    private GameConfig? _config;

    /// <summary>
    /// Gets a value indicating whether the active configuration fell back to built-in default values.
    /// </summary>
    public bool IsUsingDefaultConfig { get; private set; }

    /// <summary>
    /// Initializes a new instance of the <see cref="ConfigManager"/> class.
    /// </summary>
    /// <param name="configFilePath">Optional explicit path to the configuration file.</param>
    public ConfigManager(string? configFilePath = null)
    {
        _configFilePath = configFilePath ?? ResolveDefaultConfigPath();
    }

    /// <summary>
    /// Reads, parses, and validates the configuration file from disk.
    /// Falls back to <see cref="LoadDefaultConfig"/> if the file is missing, unreadable, or contains invalid values.
    /// </summary>
    /// <returns>A valid <see cref="GameConfig"/> instance.</returns>
    public GameConfig LoadConfig()
    {
        try
        {
            if (!File.Exists(_configFilePath))
            {
                return LoadDefaultConfig();
            }

            string jsonContent = File.ReadAllText(_configFilePath);
            JsonSerializerOptions options = new()
            {
                PropertyNameCaseInsensitive = true
            };

            RawConfigDto? dto = JsonSerializer.Deserialize<RawConfigDto>(jsonContent, options);
            if (dto == null)
            {
                return LoadDefaultConfig();
            }

            GameConfig parsedConfig = MapToGameConfig(dto);
            if (!IsValidConfig(parsedConfig))
            {
                return LoadDefaultConfig();
            }

            IsUsingDefaultConfig = false;
            _config = parsedConfig;
            return _config;
        }
        catch (Exception)
        {
            return LoadDefaultConfig();
        }
    }

    /// <summary>
    /// Creates and activates a valid default game configuration so the game remains playable.
    /// </summary>
    /// <returns>A <see cref="GameConfig"/> populated with standard default values.</returns>
    public GameConfig LoadDefaultConfig()
    {
        _config = new GameConfig
        {
            ServerUrl = "wss://exia.informatik.uni-ulm.de/lightning/ws",
            BoardHalfWidth = 10,
            BoardHalfHeight = 5,
            LightningEnabled = true,
            LightningStartRound = 4,
            Ships = new List<ShipConfig>
            {
                new() { Name = "Ruderboot", Length = 1, Amount = 1 },
                new() { Name = "Fregatte", Length = 2, Amount = 1 },
                new() { Name = "Kreuzer", Length = 3, Amount = 1 }
            }
        };

        IsUsingDefaultConfig = true;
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
    /// Validates whether a <see cref="GameConfig"/> contains playable and consistent game settings.
    /// </summary>
    /// <param name="config">The configuration instance to validate.</param>
    /// <returns><c>true</c> if all configuration values are valid; otherwise, <c>false</c>.</returns>
    public static bool IsValidConfig(GameConfig? config)
    {
        if (config == null)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(config.ServerUrl) ||
            (!config.ServerUrl.StartsWith("ws://", StringComparison.OrdinalIgnoreCase) &&
             !config.ServerUrl.StartsWith("wss://", StringComparison.OrdinalIgnoreCase)))
        {
            return false;
        }

        if (config.BoardHalfWidth <= 0 || config.BoardHalfHeight <= 0)
        {
            return false;
        }

        if (config.LightningStartRound < 1)
        {
            return false;
        }

        if (config.Ships == null || config.Ships.Count == 0)
        {
            return false;
        }

        int totalShipTiles = 0;
        foreach (ShipConfig ship in config.Ships)
        {
            if (string.IsNullOrWhiteSpace(ship.Name) || ship.Length <= 0 || ship.Amount <= 0)
            {
                return false;
            }

            bool isQuadrant = ship.Name.Contains("Quadrant", StringComparison.OrdinalIgnoreCase);
            if (isQuadrant)
            {
                if (config.BoardHalfWidth < 2 || config.BoardHalfHeight < 2)
                {
                    return false;
                }
            }
            else if (ship.Length > config.BoardHalfWidth && ship.Length > config.BoardHalfHeight)
            {
                return false;
            }

            int tilesPerShip = isQuadrant ? 4 : ship.Length;
            totalShipTiles += tilesPerShip * ship.Amount;
        }

        int boardHalfCapacity = config.BoardHalfWidth * config.BoardHalfHeight;
        return totalShipTiles <= boardHalfCapacity;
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
