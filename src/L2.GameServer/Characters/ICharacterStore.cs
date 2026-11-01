#nullable enable
using L2.GameServer.Items;

namespace L2.GameServer.Characters;

/// <summary>
/// The characters of the game database. The methods run on the packet handler's thread and block it, as the reference's do. The shortcuts and the
/// skills of a new character are not written yet: they come with the milestones that add those tables.
/// </summary>
public interface ICharacterStore
{
    /// <summary>The characters of an account, in creation order. That order is the order of the character slots.</summary>
    IReadOnlyList<CharacterRecord> ListByAccount(string accountName);

    /// <summary>The items a character carries and wears, in the order of their object ids.</summary>
    IReadOnlyList<StoredItem> ListItems(int ownerId);

    /// <summary>Writes the place and the vitals a character leaves the world with.</summary>
    void SaveState(CharacterState state);

    /// <summary>
    /// Replaces the items a character carries and wears with the given ones, keeping their object ids. An item the character no longer has is removed, and
    /// an item it gained is inserted. The items that are not carried or worn (the warehouse, the pet) are not touched.
    /// </summary>
    void SaveItems(int ownerId, IReadOnlyList<StoredItem> items);

    /// <summary>Whether a character of that name exists. The comparison is the database's, which ignores case.</summary>
    bool NameExists(string name);

    /// <summary>Sets the time, in milliseconds since the epoch, at which the character is removed.</summary>
    void SetDeleteTime(int objectId, long deleteTime);

    /// <summary>Inserts the row of a new character.</summary>
    void Create(NewCharacter character);

    /// <summary>Removes the character and the items it owns.</summary>
    void Delete(int objectId);
}
