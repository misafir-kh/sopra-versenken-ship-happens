using System;
using System.Collections.Generic;
using System.Linq;
using SopraVersenken.Config;

namespace SopraVersenken.Model;

/// <summary>
/// Manages the collection of ships belonging to either the player or the AI opponent.
/// </summary>
public class Fleet
{
    private readonly List<Ship> _ships;

    public BoardSide Side { get; }
    public IReadOnlyList<Ship> Ships => _ships;
    public int TotalShips => _ships.Count;
    public bool AllShipsPlaced => _ships.All(ship => ship.IsPlaced);

    /// <summary>
    /// Initializes a new fleet for the specified board side with the given ships.
    /// </summary>
    /// <param name="side">The owner side of this fleet.</param>
    /// <param name="ships">The ships belonging to this fleet.</param>
    public Fleet(BoardSide side, IEnumerable<Ship> ships)
    {
        ArgumentNullException.ThrowIfNull(ships);

        List<Ship> shipList = ships.ToList();
        if (shipList.Count == 0)
        {
            throw new ArgumentException("A fleet must contain at least one ship.", nameof(ships));
        }

        Side = side;
        _ships = shipList;
    }

    /// <summary>
    /// Creates a fleet for one participant based on the ship definitions in <see cref="GameConfig"/>.
    /// </summary>
    /// <param name="side">The owner side of the created fleet.</param>
    /// <param name="config">The game configuration specifying ship types and amounts.</param>
    /// <returns>A newly initialized <see cref="Fleet"/> instance.</returns>
    public static Fleet FromConfig(BoardSide side, GameConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        if (config.Ships == null || config.Ships.Count == 0)
        {
            throw new ArgumentException("Game configuration does not define any ships.", nameof(config));
        }

        List<Ship> ships = new();

        foreach (ShipConfig shipConfig in config.Ships)
        {
            if (shipConfig.Amount <= 0)
            {
                throw new ArgumentException($"Invalid ship amount ({shipConfig.Amount}) for '{shipConfig.Name}'.", nameof(config));
            }

            ShipType shipType = ShipType.FromConfig(shipConfig);

            // Instantiate independent Ship objects so each ship tracks its own position and hits
            for (int i = 0; i < shipConfig.Amount; i++)
            {
                ships.Add(new Ship(shipType));
            }
        }

        return new Fleet(side, ships);
    }

    /// <summary>
    /// Creates two identical fleets (one for the player and one for the AI opponent) from the same configuration.
    /// </summary>
    /// <param name="config">The game configuration specifying ship types and amounts.</param>
    /// <returns>A tuple containing the player's fleet and the opponent's fleet.</returns>
    public static (Fleet PlayerFleet, Fleet OpponentFleet) CreateIdenticalFleets(GameConfig config)
    {
        Fleet playerFleet = FromConfig(BoardSide.Player, config);
        Fleet opponentFleet = FromConfig(BoardSide.Opponent, config);
        return (playerFleet, opponentFleet);
    }

    /// <summary>
    /// Counts how many ships in this fleet have not been completely sunk yet.
    /// </summary>
    /// <returns>The number of remaining afloat ships.</returns>
    public int GetRemainingShips()
    {
        return _ships.Count(ship => !ship.IsSunk());
    }

    /// <summary>
    /// Checks whether every ship in this fleet has been completely sunk.
    /// </summary>
    /// <returns>True if all ships are sunk; otherwise false.</returns>
    public bool IsDefeated()
    {
        return _ships.All(ship => ship.IsSunk());
    }

    /// <summary>
    /// Finds the placed ship occupying the specified board tile, if any.
    /// </summary>
    /// <param name="tile">The tile to inspect.</param>
    /// <returns>The occupying <see cref="Ship"/>, or null if no ship occupies the tile.</returns>
    public Ship? GetShipAt(Tile tile)
    {
        ArgumentNullException.ThrowIfNull(tile);
        return _ships.FirstOrDefault(ship => ship.OccupiedTiles.Contains(tile));
    }
}
