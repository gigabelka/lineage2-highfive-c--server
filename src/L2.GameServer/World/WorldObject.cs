#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/WorldObject.java (the position, the spawn and the instance id) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;

namespace L2.GameServer.World;

/// <summary>
/// Anything with a place in the world: characters, monsters, and later items on the ground. The object keeps its position, its
/// instance id and the region it stands in. Changes that touch the registry go through <see cref="WorldRegistry"/>, which keeps the
/// region membership and the instance occupancy in step with the object.
/// </summary>
/// <remarks>
/// The reference answers "what kind of object is this" with an enum of about 87 instance types and with <c>isX()</c> helpers. The
/// port uses the C# type hierarchy and pattern matching instead; the two agree for every type that is ported.
/// </remarks>
public abstract class WorldObject
{
    private Location _position;

    protected WorldObject(WorldRegistry registry, int objectId, string name)
    {
        Registry = registry;
        ObjectId = objectId;
        Name = name;
    }

    public WorldRegistry Registry { get; }

    public int ObjectId { get; }

    public string Name { get; set; }

    public Location Position => _position;

    public int X => _position.X;

    public int Y => _position.Y;

    public int Z => _position.Z;

    public int Heading => _position.Heading;

    /// <summary>The instance this object belongs to. 0 is the shared world; a negative value is never set.</summary>
    public int InstanceId { get; private set; }

    /// <summary>True while the object is in the registry and in a region.</summary>
    public bool IsSpawned { get; internal set; }

    /// <summary>The region the object stands in, or null while it is not spawned.</summary>
    public WorldRegion? Region { get; internal set; }

    /// <summary>
    /// Moves the object. An object in the world changes region when its new position is in another one, and the registry updates
    /// who can see it.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The object is in the world and the new position is outside the map.</exception>
    public void SetXyz(int x, int y, int z) => Registry.Relocate(this, x, y, z);

    public void SetHeading(int heading) => _position = _position with { Heading = heading };

    /// <summary>
    /// Moves the object into another instance. Returns false, and changes nothing, when the instance does not exist or the id is
    /// negative.
    /// </summary>
    public bool SetInstanceId(int instanceId) => Registry.SetInstanceId(this, instanceId);

    /// <summary>Puts the object into the world at a point, in an instance that already exists, and makes it visible to what stands nearby.</summary>
    public void SpawnMe(int x, int y, int z, int instanceId = WorldRegistry.UniverseInstanceId) =>
        Registry.Spawn(this, x, y, z, instanceId);

    /// <summary>Removes the object from the world. Its region no longer lists it, and nothing sees it.</summary>
    public void DecayMe() => Registry.Decay(this);

    /// <summary>The 2D distance to another object.</summary>
    public double CalculateDistance2D(WorldObject other) => Math.Sqrt(SquaredDistance2D(other));

    /// <summary>The 3D distance to another object.</summary>
    public double CalculateDistance3D(WorldObject other) => Math.Sqrt(SquaredDistance3D(other));

    internal void SetPosition(int x, int y, int z) => _position = _position with { X = x, Y = y, Z = z };

    internal void SetInstanceIdUnchecked(int instanceId) => InstanceId = instanceId;

    /// <summary>
    /// Called when the region of this object is switched on or off. A region that goes inactive turns off the AI of the objects
    /// inside it; the classes that have AI override this.
    /// </summary>
    protected internal virtual void OnRegionActivityChanged(bool active)
    {
    }

    private double SquaredDistance2D(WorldObject other)
    {
        var dx = (double)(X - other.X);
        var dy = (double)(Y - other.Y);
        return (dx * dx) + (dy * dy);
    }

    private double SquaredDistance3D(WorldObject other)
    {
        var dz = (double)(Z - other.Z);
        return SquaredDistance2D(other) + (dz * dz);
    }
}
