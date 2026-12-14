using System;

namespace SopraVersenken.Persistence;

/// <summary>
/// Represents one of the fixed save slots and its current occupancy metadata.
/// </summary>
public class SaveSlot
{
    public int SlotNumber { get; }
    public string RelativePath { get; }
    public string FullPath { get; }
    public string PreviewImagePath { get; }
    public bool Occupied { get; }
    public DateTime? LastSavedAt { get; }
    public string? Summary { get; }

    public SaveSlot(
        int slotNumber,
        string relativePath,
        string fullPath,
        string previewImagePath,
        bool occupied,
        DateTime? lastSavedAt = null,
        string? summary = null)
    {
        SlotNumber = slotNumber;
        RelativePath = relativePath;
        FullPath = fullPath;
        PreviewImagePath = previewImagePath;
        Occupied = occupied;
        LastSavedAt = lastSavedAt;
        Summary = summary;
    }

    /// <summary>
    /// Returns whether a save file currently occupies this slot.
    /// </summary>
    public bool IsOccupied() => Occupied;
}
