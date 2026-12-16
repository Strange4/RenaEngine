// AI contribution: No substantial AI-generated code
using System.Runtime.Serialization;

namespace BattleshipServer.Game.Models;

[DataContract]
public class ShipPlacement
{
    [DataMember(Order = 1)]
    public ShipName Name { get; init; } = ShipName.ShipNameUnknown;

    [DataMember(Order = 2)]
    public ShipOrientation Orientation { get; init; } = ShipOrientation.ShipOrientationUnknown;

    [DataMember(Order = 3)]
    public Coordinate StartCoordinate { get; init; } = new Coordinate();

    public Ship ToShip() =>
        new()
        {
            Name = this.Name,
            Orientation = this.Orientation,
            StartCoordinate = this.StartCoordinate,
        };
}

[DataContract]
public class ShipState
{
    [DataMember(Order = 1)]
    public ShipName Name { get; init; } = ShipName.ShipNameUnknown;

    [DataMember(Order = 2)]
    public ShipOrientation Orientation { get; init; } = ShipOrientation.ShipOrientationUnknown;

    [DataMember(Order = 3)]
    public Coordinate StartCoordinate { get; init; } = new Coordinate();

    [DataMember(Order = 4)]
    public int Size { get; init; }
}

public class Ship
{
    public ShipName Name { get; init; } = ShipName.ShipNameUnknown;

    public ShipOrientation Orientation { get; init; } = ShipOrientation.ShipOrientationUnknown;

    public Coordinate StartCoordinate { get; init; } = new Coordinate();

    public int Size =>
        this.Name switch
        {
            ShipName.Carrier => 5,
            ShipName.Battleship => 4,
            ShipName.Cruiser => 3,
            ShipName.Submarine => 3,
            ShipName.Destroyer => 2,
            _ => 0,
        };

    public bool IsOutsideBoard(int boardSize)
    {
        // Convention: Horizontal ships are placed from left to right, vertical ships are placed from top to bottom
        if (this.Size == 0)
            return true;
        if (this.StartCoordinate.X < 0 || this.StartCoordinate.Y < 0)
            return true;
        if (this.Orientation == ShipOrientation.Horizontal)
        {
            return (this.StartCoordinate.X + this.Size > boardSize) || (this.StartCoordinate.Y >= boardSize);
        }
        if (this.Orientation == ShipOrientation.Vertical)
        {
            return (this.StartCoordinate.X >= boardSize) || (this.StartCoordinate.Y + this.Size > boardSize);
        }
        return true;
    }

    public bool IsShipSunk(List<ShotRecord> shotsFired)
    {
        bool isHorizontal = this.Orientation == ShipOrientation.Horizontal;
        for (int i = 0; i < this.Size; i++)
        {
            int x = isHorizontal ? this.StartCoordinate.X + i : this.StartCoordinate.X;
            int y = isHorizontal ? this.StartCoordinate.Y : this.StartCoordinate.Y + i;
            if (!shotsFired.Any(s => s.Coordinate.X == x && s.Coordinate.Y == y))
                return false;
        }
        return true;
    }

    public ShipState ToShipState() =>
        new()
        {
            Name = this.Name,
            Orientation = this.Orientation,
            Size = this.Size,
            StartCoordinate = this.StartCoordinate,
        };

    public override bool Equals(object? other)
    {
        if (other is not Ship otherShip)
            return false;
        if (ReferenceEquals(this, otherShip))
            return true;
        return this.Name == otherShip.Name && this.Orientation == otherShip.Orientation && this.StartCoordinate == otherShip.StartCoordinate;
    }

    public static bool operator ==(Ship? left, Ship? right)
    {
        if (left is null)
            return right is null;
        return left.Equals(right);
    }

    public static bool operator !=(Ship? left, Ship? right) => !(left == right);

    public override int GetHashCode()
    {
        return HashCode.Combine(this.Name, this.Orientation, this.StartCoordinate);
    }
}
