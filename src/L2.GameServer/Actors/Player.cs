#nullable enable
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// A character in the world. The character record (class, level, inventory and so on) is loaded in M3d; this class holds the identity
/// the registry needs: the object id, the character id from the database and the account that owns it.
/// </summary>
public sealed class Player(WorldRegistry registry, int objectId, string name, int characterId, string accountName)
    : Playable(registry, objectId, name)
{
    /// <summary>The primary key of the character in the <c>characters</c> table. It differs from <see cref="WorldObject.ObjectId"/>.</summary>
    public int CharacterId { get; } = characterId;

    public string AccountName { get; } = accountName;
}
