#nullable enable
namespace L2.GameServer.World;

/// <summary>
/// A point in the world: coordinates and heading. The instance is a property of the object that stands there, not of the point,
/// so it is not part of the location.
/// </summary>
public readonly record struct Location(int X, int Y, int Z, int Heading = 0);
