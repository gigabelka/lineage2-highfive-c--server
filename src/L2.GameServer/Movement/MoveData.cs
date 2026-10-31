#nullable enable
namespace L2.GameServer.Movement;

/// <summary>
/// The state of one move. The position is kept to a fraction of a unit, because a creature covers a few units per tick and whole
/// coordinates would lose that distance at every step.
/// </summary>
internal sealed class MoveData(int startTime, int destinationX, int destinationY, int destinationZ)
{
    public int StartTime { get; } = startTime;

    public int DestinationX { get; } = destinationX;

    public int DestinationY { get; } = destinationY;

    public int DestinationZ { get; } = destinationZ;

    /// <summary>The tick at which the position was last computed.</summary>
    public int Timestamp { get; set; } = startTime;

    public double XAccurate { get; set; }

    public double YAccurate { get; set; }

    /// <summary>False until the first update, which takes the position the creature has at that moment.</summary>
    public bool Started { get; set; }
}
