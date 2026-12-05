using SopraVersenken.Config;
using SopraVersenken.Logic;
using SopraVersenken.Model;
using Xunit;

namespace SopraVersenken.Tests;

public class PlacementTests
{
    private static Ship CreateShip(string name, int length)
    {
        ShipType type = ShipType.FromConfig(new ShipConfig
        {
            Name = name,
            Length = length,
            Amount = 1
        });
        return new Ship(type);
    }

    [Fact]
    public void TryPlaceShip_ValidPositionInsideHalf_PlacesShipAndOccupiesTiles()
    {
        // Arrange
        BoardHalf half = new(BoardSide.Player, width: 10, height: 5);
        Ship cruiser = CreateShip("Kreuzer", length: 3);

        // Act
        bool placed = PlacementValidator.TryPlaceShip(half, cruiser, startX: 2, startY: 1, Orientation.Horizontal);

        // Assert
        Assert.True(placed);
        Assert.True(cruiser.IsPlaced);
        Assert.Equal(3, cruiser.OccupiedTiles.Count);
        Assert.True(half.GetTile(2, 1).IsOccupied);
        Assert.True(half.GetTile(3, 1).IsOccupied);
        Assert.True(half.GetTile(4, 1).IsOccupied);
    }

    [Fact]
    public void TryPlaceShip_ExceedingBoardHalfBoundary_ReturnsFalse()
    {
        // Arrange: length 3 placed horizontally at x = 8 on width 10 extends to x = 10 (out of bounds)
        BoardHalf half = new(BoardSide.Player, width: 10, height: 5);
        Ship cruiser = CreateShip("Kreuzer", length: 3);

        // Act
        bool placed = PlacementValidator.TryPlaceShip(half, cruiser, startX: 8, startY: 0, Orientation.Horizontal);

        // Assert
        Assert.False(placed);
        Assert.False(cruiser.IsPlaced);
        Assert.Empty(cruiser.OccupiedTiles);
    }

    [Fact]
    public void TryPlaceShip_OverlappingExistingShip_ReturnsFalse()
    {
        // Arrange
        BoardHalf half = new(BoardSide.Player, width: 10, height: 5);
        Ship firstShip = CreateShip("Kreuzer", length: 3);
        Ship secondShip = CreateShip("Fregatte", length: 2);
        Assert.True(PlacementValidator.TryPlaceShip(half, firstShip, startX: 1, startY: 2, Orientation.Horizontal));

        // Act: vertical placement at (2, 1) overlaps (2, 2) of firstShip
        bool overlappingPlaced = PlacementValidator.TryPlaceShip(half, secondShip, startX: 2, startY: 1, Orientation.Vertical);

        // Assert
        Assert.False(overlappingPlaced);
        Assert.False(secondShip.IsPlaced);
        Assert.False(half.GetTile(2, 1).IsOccupied);
    }
}
