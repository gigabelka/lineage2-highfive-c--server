#nullable enable
using L2.GameServer.Items;

namespace L2.GameServer.Characters;

/// <summary>
/// The characters of the game database. The methods run on the packet handler's thread and block it, as the reference's do. The shortcuts of a new
/// character are not written yet: they come with the milestone that adds that table.
/// </summary>
public interface ICharacterStore
{
    /// <summary>The characters of an account, in creation order. That order is the order of the character slots.</summary>
    IReadOnlyList<CharacterRecord> ListByAccount(string accountName);

    /// <summary>The items a character carries and wears, in the order of their object ids.</summary>
    IReadOnlyList<StoredItem> ListItems(int ownerId);

    /// <summary>The items a character keeps in a warehouse or in its freight, in the order of their object ids.</summary>
    /// <param name="ownerId">The character the items belong to.</param>
    /// <param name="location">The warehouse or the freight; the other locations have no rows of their own.</param>
    IReadOnlyList<StoredItem> ListContainerItems(int ownerId, ItemLocation location);

    /// <summary>
    /// Replaces the items a character keeps in a warehouse or in its freight. The carried and worn items are not touched. A refund is not stored: it
    /// lives as long as the character does.
    /// </summary>
    void SaveContainerItems(int ownerId, ItemLocation location, IReadOnlyList<StoredItem> items);

    /// <summary>Writes the place and the vitals a character leaves the world with.</summary>
    void SaveState(CharacterState state);

    /// <summary>
    /// Replaces the items a character carries and wears with the given ones, keeping their object ids. An item the character no longer has is removed, and
    /// an item it gained is inserted. The items that are not carried or worn (the warehouse, the pet) are not touched.
    /// </summary>
    void SaveItems(int ownerId, IReadOnlyList<StoredItem> items);

    /// <summary>The skills a character learned, in the order of their ids, from the <c>character_skills</c> rows of its first class.</summary>
    IReadOnlyList<StoredSkill> ListSkills(int ownerId);

    /// <summary>
    /// Replaces the skills a character learned. A skill it no longer knows is removed, and one it gained is inserted. The item and other temporary skills
    /// are not among them, as the reference does not store those either.
    /// </summary>
    void SaveSkills(int ownerId, IReadOnlyList<StoredSkill> skills);

    /// <summary>The worn hennas of a character, in slot order.</summary>
    IReadOnlyList<StoredHenna> ListHennas(int ownerId);

    /// <summary>Replaces the worn hennas of a character. The reference writes each change at once; the port writes them with the rest of the character.</summary>
    void SaveHennas(int ownerId, IReadOnlyList<StoredHenna> hennas);

    /// <summary>The servitor a character had out when it was last saved, or null when it had none.</summary>
    StoredSummon? FindSummon(int ownerId);

    /// <summary>Replaces the servitor a character has stored. A character has at most one stored servitor.</summary>
    void SaveSummon(int ownerId, StoredSummon summon);

    /// <summary>Forgets the servitor a character has stored, if it has one.</summary>
    void RemoveSummon(int ownerId);

    /// <summary>The item reuse delays a character still has running, from the <c>character_item_reuse_save</c> rows.</summary>
    IReadOnlyList<StoredItemReuse> ListItemReuse(int ownerId);

    /// <summary>
    /// Replaces the item reuse delays of a character. The stamps that have passed are not written; a character whose delays have all passed has no rows.
    /// </summary>
    void SaveItemReuse(int ownerId, IReadOnlyList<StoredItemReuse> stamps);

    /// <summary>Whether a character of that name exists. The comparison is the database's, which ignores case.</summary>
    bool NameExists(string name);

    /// <summary>Sets the time, in milliseconds since the epoch, at which the character is removed.</summary>
    void SetDeleteTime(int objectId, long deleteTime);

    /// <summary>Inserts the row of a new character.</summary>
    void Create(NewCharacter character);

    /// <summary>Removes the character and the items it owns.</summary>
    void Delete(int objectId);
}
