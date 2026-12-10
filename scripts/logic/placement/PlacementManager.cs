using System;
using System.Collections.Generic;
using System.Linq;
using SopraVersenken.Model;

namespace SopraVersenken.Logic;

/// <summary>
/// Manages ship placement, rotation, repositioning, and confirmation for one participant's fleet.
/// </summary>
public class PlacementManager
{
    private const int MaxRandomPlacementAttempts = 100;
    public BoardHalf Half { get; }
    public Fleet Fleet { get; }
    public bool IsConfirmed { get; private set; }

    /// <summary>
    /// Initializes a new placement manager bound to a specific board half and fleet.
    /// </summary>
    /// <param name="half">The board half on which ships will be placed.</param>
    /// <param name="fleet">The fleet belonging to the same participant.</param>
    public PlacementManager(BoardHalf half, Fleet fleet)
    {
        ArgumentNullException.ThrowIfNull(half);
        ArgumentNullException.ThrowIfNull(fleet);

        if (half.Side != fleet.Side)
        {
            throw new ArgumentException("Board half side and fleet side must match.", nameof(fleet));
        }

        Half = half;
        Fleet = fleet;
        IsConfirmed = false;
    }

    /// <summary>
    /// Validates whether a ship can be placed at the given coordinates and orientation.
    /// </summary>
    public bool ValidatePlacement(Ship ship, int startX, int startY, Orientation orientation)
    {
        return PlacementValidator.IsValidPlacement(Half, ship, startX, startY, orientation);
    }

    /// <summary>
    /// Attempts to place a ship from the managed fleet onto the board half.
    /// </summary>
    public bool PlaceShip(Ship ship, int startX, int startY, Orientation orientation)
    {
        EnsureOwnedAndEditable(ship);
        return PlacementValidator.TryPlaceShip(Half, ship, startX, startY, orientation);
    }

    /// <summary>
    /// Attempts to move an already placed ship to new anchor coordinates while keeping its orientation.
    /// </summary>
    public bool RepositionShip(Ship ship, int newStartX, int newStartY)
    {
        EnsureOwnedAndEditable(ship);
        return PlacementValidator.TryPlaceShip(Half, ship, newStartX, newStartY, ship.Orientation);
    }

    /// <summary>
    /// Attempts to rotate a ship by 90 degrees.
    /// If the ship is already placed, validates the new orientation at its current anchor and keeps the old placement on failure.
    /// </summary>
    public bool RotateShip(Ship ship)
    {
        EnsureOwnedAndEditable(ship);

        Orientation rotatedOrientation = ship.Orientation == Orientation.Horizontal
            ? Orientation.Vertical
            : Orientation.Horizontal;

        if (!ship.IsPlaced)
        {
            ship.Rotate();
            return true;
        }

        return PlacementValidator.TryPlaceShip(Half, ship, ship.StartX, ship.StartY, rotatedOrientation);
    }

    /// <summary>
    /// Automatically places all ships of the managed fleet onto random valid positions on the board half.
    /// </summary>
    /// <param name="random">Optional random generator for deterministic testing.</param>
    public void PlaceFleetRandomly(Random? random = null)
    {
        if (IsConfirmed)
        {
            throw new InvalidOperationException("Cannot randomize placements after placement has been confirmed.");
        }

        Random rng = random ?? Random.Shared;

        // Place larger ships first to minimize dead-end board configurations
        List<Ship> orderedShips = Fleet.Ships
            .OrderByDescending(ship => ship.Type.TileCount)
            .ToList();

        for (int attempt = 0; attempt < MaxRandomPlacementAttempts; attempt++)
        {
            ResetPlacements();
            bool allPlaced = true;

            foreach (Ship ship in orderedShips)
            {
                if (!TryPlaceSingleShipRandomly(ship, rng))
                {
                    allPlaced = false;
                    break;
                }
            }

            if (allPlaced && CheckAllShipsPlaced())
            {
                return;
            }
        }

        throw new InvalidOperationException($"Failed to find a valid random fleet placement after {MaxRandomPlacementAttempts} attempts.");
    }

    /// <summary>
    /// Checks whether every ship in the fleet has been validly placed.
    /// </summary>
    public bool CheckAllShipsPlaced()
    {
        return Fleet.AllShipsPlaced;
    }

    /// <summary>
    /// Finalizes the fleet placement so ships can no longer be moved during the attack phase.
    /// </summary>
    public void ConfirmPlacement()
    {
        if (!CheckAllShipsPlaced())
        {
            throw new InvalidOperationException("Cannot confirm placement before all ships in the fleet are placed.");
        }

        IsConfirmed = true;
    }

    /// <summary>
    /// Clears all current ship placements in the fleet (allowed only before confirmation).
    /// </summary>
    public void ResetPlacements()
    {
        if (IsConfirmed)
        {
            throw new InvalidOperationException("Cannot reset placements after placement has been confirmed.");
        }

        foreach (Ship ship in Fleet.Ships)
        {
            ship.ClearPlacement();
        }
    }

    private bool TryPlaceSingleShipRandomly(Ship ship, Random rng)
    {
        List<(int X, int Y, Orientation Orientation)> candidates = new(Half.Width * Half.Height * 2);

        for (int x = 0; x < Half.Width; x++)
        {
            for (int y = 0; y < Half.Height; y++)
            {
                candidates.Add((x, y, Orientation.Horizontal));
                if (!ship.Type.IsQuadrant)
                {
                    candidates.Add((x, y, Orientation.Vertical));
                }
            }
        }

        // Fisher-Yates shuffle for unbiased random selection
        for (int i = candidates.Count - 1; i > 0; i--)
        {
            int j = rng.Next(i + 1);
            (candidates[i], candidates[j]) = (candidates[j], candidates[i]);
        }

        foreach ((int x, int y, Orientation orientation) in candidates)
        {
            if (PlaceShip(ship, x, y, orientation))
            {
                return true;
            }
        }

        return false;
    }
    private void EnsureOwnedAndEditable(Ship ship)
    {
        ArgumentNullException.ThrowIfNull(ship);

        if (IsConfirmed)
        {
            throw new InvalidOperationException("Ships cannot be moved or rotated after placement has been confirmed.");
        }

        bool belongsToFleet = false;
        foreach (Ship ownedShip in Fleet.Ships)
        {
            if (ReferenceEquals(ownedShip, ship))
            {
                belongsToFleet = true;
                break;
            }
        }

        if (!belongsToFleet)
        {
            throw new ArgumentException("The specified ship does not belong to this placement manager's fleet.", nameof(ship));
        }
    }

/// <summary>
    /// Restores the placement confirmation flag when loading a saved match.
    /// </summary>
    /// <param name="isConfirmed"><c>true</c> if the fleet placement was already confirmed.</param>
    public void RestoreConfirmedState(bool isConfirmed)
    {
        if (isConfirmed && !CheckAllShipsPlaced())
        {
            throw new InvalidOperationException("Cannot restore confirmed placement when ships are unplaced.");
        }

        IsConfirmed = isConfirmed;
    }
}
