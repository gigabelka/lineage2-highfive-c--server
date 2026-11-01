#nullable enable
namespace L2.GameServer.World;

/// <summary>
/// The source of object ids for the objects the world makes on its own, such as the servitor a skill summons. The host registers it over the object id
/// allocator, which it fills at start-up, so the source is named by its function and not by the allocator.
/// </summary>
/// <param name="next">The function that gives the next free object id.</param>
public sealed class ObjectIdSource(Func<int> next)
{
    /// <summary>The next free object id.</summary>
    public int Next() => next();
}
