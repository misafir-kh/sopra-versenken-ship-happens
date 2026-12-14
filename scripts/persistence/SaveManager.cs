using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using SopraVersenken.Model;

namespace SopraVersenken.Persistence;

/// <summary>
/// Manages the fixed JSON save slots under relative paths (<c>saves/slot_1.json</c> to <c>saves/slot_3.json</c>).
/// </summary>
public class SaveManager
{
    public const int SlotCount = 3;
    public const string RelativeSaveDirectory = "saves";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly string _baseDirectory;

    public SaveManager(string? baseDirectory = null)
    {
        _baseDirectory = string.IsNullOrWhiteSpace(baseDirectory)
            ? ResolveDefaultBaseDirectory()
            : baseDirectory;
    }

    /// <summary>
    /// Returns the fixed relative JSON path for a 1-based slot number (1..3).
    /// </summary>
    public static string GetRelativeSlotPath(int slotNumber)
    {
        ValidateSlotNumber(slotNumber);
        return Path.Combine(RelativeSaveDirectory, $"slot_{slotNumber}.json");
    }

    /// <summary>
    /// Returns all save slots with their current occupancy status and metadata.
    /// </summary>
    public IReadOnlyList<SaveSlot> GetSaveSlots()
    {
        List<SaveSlot> slots = new(SlotCount);
        for (int slotNumber = 1; slotNumber <= SlotCount; slotNumber++)
        {
            slots.Add(GetSlot(slotNumber));
        }

        return slots;
    }

    /// <summary>
    /// Reads the current metadata for a single 1-based save slot (1..3).
    /// </summary>
    public SaveSlot GetSlot(int slotNumber)
    {
        string relativePath = GetRelativeSlotPath(slotNumber);
        string fullPath = Path.Combine(_baseDirectory, relativePath);
        string previewPath = Path.Combine(_baseDirectory, RelativeSaveDirectory, $"slot_{slotNumber}.png");

        if (!File.Exists(fullPath))
        {
            return new SaveSlot(slotNumber, relativePath, fullPath, previewPath, occupied: false);
        }

        DateTime lastSavedAt = File.GetLastWriteTime(fullPath);
        string? summary = TryReadSlotSummary(fullPath, ref lastSavedAt);
        return new SaveSlot(slotNumber, relativePath, fullPath, previewPath, occupied: true, lastSavedAt, summary);
    }

    /// <summary>
    /// Serializes the active <see cref="Game"/> state into the specified JSON save slot (1..3).
    /// </summary>
    public SaveSlot SaveGame(
        int slotNumber,
        Game game,
        bool playerPlacementConfirmed = false,
        bool aiPlacementConfirmed = false,
        byte[]? previewPngBytes = null,
        IDictionary<string, bool>? specialAbilitiesState = null)
    {
        ArgumentNullException.ThrowIfNull(game);

        string relativePath = GetRelativeSlotPath(slotNumber);
        string fullPath = Path.Combine(_baseDirectory, relativePath);
        string previewPath = Path.Combine(_baseDirectory, RelativeSaveDirectory, $"slot_{slotNumber}.png");
        string saveDirectory = Path.GetDirectoryName(fullPath)!;

        Directory.CreateDirectory(saveDirectory);

        SaveData saveData = SaveData.FromGame(
            game,
            playerPlacementConfirmed,
            aiPlacementConfirmed,
            specialAbilitiesState);

        string json = JsonSerializer.Serialize(saveData, JsonOptions);
        string tempPath = fullPath + ".tmp";
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, fullPath, overwrite: true);

        if (previewPngBytes is { Length: > 0 })
        {
            File.WriteAllBytes(previewPath, previewPngBytes);
        }
        else if (File.Exists(previewPath))
        {
            File.Delete(previewPath);
        }

        return GetSlot(slotNumber);
    }

    /// <summary>
    /// Loads and validates the saved match from the specified JSON save slot (1..3).
    /// </summary>
    /// <exception cref="FileNotFoundException">Thrown when no save file exists in the given slot.</exception>
    /// <exception cref="InvalidDataException">Thrown when the save file is empty, malformed JSON, or contains inconsistent match state.</exception>
    public LoadedGameState LoadGame(int slotNumber)
    {
        string relativePath = GetRelativeSlotPath(slotNumber);
        string fullPath = Path.Combine(_baseDirectory, relativePath);

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException(
                $"No save file found for Slot {slotNumber} ({relativePath}).",
                fullPath);
        }

        string json;
        try
        {
            json = File.ReadAllText(fullPath);
        }
        catch (IOException ex)
        {
            throw new InvalidDataException(
                $"Save file for Slot {slotNumber} ({relativePath}) could not be read.",
                ex);
        }

        if (string.IsNullOrWhiteSpace(json))
        {
            throw new InvalidDataException(
                $"Save file for Slot {slotNumber} ({relativePath}) is empty or corrupted.");
        }

        SaveData? saveData;
        try
        {
            saveData = JsonSerializer.Deserialize<SaveData>(json, JsonOptions);
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException(
                $"Save file for Slot {slotNumber} ({relativePath}) is corrupted and cannot be parsed.",
                ex);
        }

        if (saveData == null)
        {
            throw new InvalidDataException(
                $"Save file for Slot {slotNumber} ({relativePath}) contains no valid match data.");
        }

        return saveData.RestoreGame();
    }

    /// <summary>
    /// Deletes the save file and optional preview thumbnail for the given 1-based slot (1..3).
    /// </summary>
    /// <exception cref="FileNotFoundException">Thrown when the selected save slot is already empty.</exception>
    public SaveSlot DeleteSave(int slotNumber)
    {
        string relativePath = GetRelativeSlotPath(slotNumber);
        string fullPath = Path.Combine(_baseDirectory, relativePath);
        string previewPath = Path.Combine(_baseDirectory, RelativeSaveDirectory, $"slot_{slotNumber}.png");

        if (!File.Exists(fullPath))
        {
            throw new FileNotFoundException(
                $"Cannot delete Slot {slotNumber}: no save file exists at {relativePath}.",
                fullPath);
        }

        File.Delete(fullPath);

        if (File.Exists(previewPath))
        {
            File.Delete(previewPath);
        }

        return GetSlot(slotNumber);
    }

    private static string? TryReadSlotSummary(string fullPath, ref DateTime lastSavedAt)
    {
        try
        {
            string json = File.ReadAllText(fullPath);
            SaveData? data = JsonSerializer.Deserialize<SaveData>(json, JsonOptions);
            if (data == null)
            {
                return "Corrupted save file";
            }

            if (data.SavedAt != default)
            {
                lastSavedAt = data.SavedAt;
            }

            return string.IsNullOrWhiteSpace(data.Summary) ? null : data.Summary;
        }
        catch
        {
            return "Corrupted save file";
        }
    }

    private static void ValidateSlotNumber(int slotNumber)
    {
        if (slotNumber < 1 || slotNumber > SlotCount)
        {
            throw new ArgumentOutOfRangeException(
                nameof(slotNumber),
                slotNumber,
                $"Save slot number must be between 1 and {SlotCount}.");
        }
    }

    private static string ResolveDefaultBaseDirectory()
    {
        string cwd = Directory.GetCurrentDirectory();
        if (File.Exists(Path.Combine(cwd, "project.godot")))
        {
            return cwd;
        }

        string? exeDir = Path.GetDirectoryName(Environment.ProcessPath);
        return !string.IsNullOrWhiteSpace(exeDir) && Directory.Exists(exeDir) ? exeDir : cwd;
    }
}
