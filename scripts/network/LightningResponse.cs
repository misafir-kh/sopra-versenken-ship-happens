using System;
using System.Text.Json;
using SopraVersenken.Model;

namespace SopraVersenken.Network;

/// <summary>
/// Parses and validates incoming JSON responses from the lightning server against the specification schemas.
/// </summary>
public sealed class LightningResponse
{
    public const string RequestErrorType = "REQUEST_ERROR";
    public const string NoLightningType = "NO_LIGHTNING";
    public const string LightningStruckType = "LIGHTNING_STRUCK";

    /// <summary>
    /// Gets the parsed response status.
    /// </summary>
    public LightningStatus Status { get; }

    /// <summary>
    /// Gets the zero-based target column index when <see cref="Status"/> is <see cref="LightningStatus.LightningStruck"/>.
    /// </summary>
    public int? TargetX { get; }

    /// <summary>
    /// Gets the zero-based target row index when <see cref="Status"/> is <see cref="LightningStatus.LightningStruck"/>.
    /// </summary>
    public int? TargetY { get; }

    /// <summary>
    /// Gets the optional error description when <see cref="Status"/> is <see cref="LightningStatus.RequestError"/>.
    /// </summary>
    public string? ErrorMessage { get; }

    private LightningResponse(
        LightningStatus status,
        int? targetX = null,
        int? targetY = null,
        string? errorMessage = null)
    {
        Status = status;
        TargetX = targetX;
        TargetY = targetY;
        ErrorMessage = errorMessage;
    }

    /// <summary>
    /// Parses a raw server JSON message, enforcing the exact JSON schema and board half bounds.
    /// </summary>
    /// <param name="rawJson">The raw JSON string received from the WebSocket server.</param>
    /// <param name="boardWidth">The width (<c>x</c>) of one board half for bounds validation.</param>
    /// <param name="boardHeight">The height (<c>y</c>) of one board half for bounds validation.</param>
    /// <returns>A validated <see cref="LightningResponse"/> instance.</returns>
    /// <exception cref="FormatException">Thrown when the JSON violates the message schema or contains out-of-bounds coordinates.</exception>
    public static LightningResponse ParseResponse(string rawJson, int boardWidth, int boardHeight)
    {
        if (string.IsNullOrWhiteSpace(rawJson))
        {
            throw new FormatException("Lightning server response must not be empty.");
        }

        JsonDocument document;
        try
        {
            document = JsonDocument.Parse(rawJson);
        }
        catch (JsonException ex)
        {
            throw new FormatException($"Lightning server response is not valid JSON: {ex.Message}", ex);
        }

        using (document)
        {
            JsonElement root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                throw new FormatException("Lightning server response root must be a JSON object.");
            }

            if (!root.TryGetProperty("messageType", out JsonElement typeElement) ||
                typeElement.ValueKind != JsonValueKind.String)
            {
                throw new FormatException("Lightning server response is missing a string 'messageType' property.");
            }

            string? messageType = typeElement.GetString();

            return messageType switch
            {
                NoLightningType => ParseNoLightning(root),
                RequestErrorType => ParseRequestError(root),
                LightningStruckType => ParseLightningStruck(root, boardWidth, boardHeight),
                _ => throw new FormatException($"Unknown lightning messageType '{messageType}'.")
            };
        }
    }

    /// <summary>
    /// Converts this parsed response into a domain <see cref="LightningEvent"/> for <paramref name="side"/>.
    /// </summary>
    public LightningEvent ToDomainEvent(BoardSide side, int roundNumber)
    {
        return Status switch
        {
            LightningStatus.LightningStruck => LightningEvent.Struck(side, roundNumber, TargetX!.Value, TargetY!.Value),
            LightningStatus.NoLightning => LightningEvent.NoLightning(side, roundNumber),
            LightningStatus.RequestError => LightningEvent.RequestError(side, roundNumber, ErrorMessage),
            _ => throw new InvalidOperationException($"Unexpected response status {Status}.")
        };
    }

    private static LightningResponse ParseNoLightning(JsonElement root)
    {
        EnsureOnlyAllowedProperties(root, "messageType");
        return new LightningResponse(LightningStatus.NoLightning);
    }

    private static LightningResponse ParseRequestError(JsonElement root)
    {
        EnsureOnlyAllowedProperties(root, "messageType", "error");

        string? error = null;
        if (root.TryGetProperty("error", out JsonElement errorElement))
        {
            if (errorElement.ValueKind != JsonValueKind.String)
            {
                throw new FormatException("Property 'error' in REQUEST_ERROR must be a string.");
            }

            error = errorElement.GetString();
        }

        return new LightningResponse(LightningStatus.RequestError, errorMessage: error);
    }

    private static LightningResponse ParseLightningStruck(JsonElement root, int boardWidth, int boardHeight)
    {
        EnsureOnlyAllowedProperties(root, "messageType", "position");

        if (!root.TryGetProperty("position", out JsonElement posElement) ||
            posElement.ValueKind != JsonValueKind.Object)
        {
            throw new FormatException("LIGHTNING_STRUCK response requires a 'position' object.");
        }

        EnsureOnlyAllowedProperties(posElement, "x", "y");

        if (!posElement.TryGetProperty("x", out JsonElement xElement) || !xElement.TryGetInt32(out int x))
        {
            throw new FormatException("LIGHTNING_STRUCK 'position.x' must be an integer.");
        }

        if (!posElement.TryGetProperty("y", out JsonElement yElement) || !yElement.TryGetInt32(out int y))
        {
            throw new FormatException("LIGHTNING_STRUCK 'position.y' must be an integer.");
        }

        if (x < 0 || x >= boardWidth || y < 0 || y >= boardHeight)
        {
            throw new FormatException(
                $"LIGHTNING_STRUCK position ({x}, {y}) lies outside the board half ({boardWidth}x{boardHeight}).");
        }

        return new LightningResponse(LightningStatus.LightningStruck, targetX: x, targetY: y);
    }

    private static void EnsureOnlyAllowedProperties(JsonElement obj, params string[] allowedNames)
    {
        foreach (JsonProperty prop in obj.EnumerateObject())
        {
            bool allowed = false;
            foreach (string name in allowedNames)
            {
                if (string.Equals(prop.Name, name, StringComparison.Ordinal))
                {
                    allowed = true;
                    break;
                }
            }

            if (!allowed)
            {
                throw new FormatException($"Unexpected property '{prop.Name}' violates strict JSON schema (additionalProperties: false).");
            }
        }
    }
}
