#nullable enable
using L2.GameServer.World;

namespace L2.GameServer.Instances;

/// <summary>
/// Creates and destroys the dynamic instances. The reserved instances (-1 and 0) always exist and are never destroyed.
/// </summary>
public interface IInstanceManager
{
    /// <summary>
    /// Creates a dynamic instance and returns its id. The id is the first free one from 300000 upwards. The exit location is where
    /// the occupants are sent when the instance is destroyed; it must lie inside the map.
    /// </summary>
    int CreateInstance(bool pvp, Location exitLocation);

    /// <summary>
    /// Destroys an instance. Its NPCs are removed from the world, its occupants are sent to the exit location in the shared world,
    /// and it is removed from the registry. Returns false, and changes nothing, for a reserved or unknown id.
    /// </summary>
    bool DestroyInstance(int instanceId);

    /// <summary>The instance with the id, or null when there is none.</summary>
    InstanceWorld? Find(int instanceId);
}
