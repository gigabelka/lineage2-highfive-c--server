#nullable enable
namespace L2.GameServer.Characters;

/// <summary>
/// The characters of the game database. Creation is not here yet: it comes with the milestone that creates a character, because it writes the
/// items and the stats the creation derives. The methods run on the packet handler's thread and block it, as the reference's do.
/// </summary>
public interface ICharacterStore
{
    /// <summary>The characters of an account, in creation order. That order is the order of the character slots.</summary>
    IReadOnlyList<CharacterRecord> ListByAccount(string accountName);

    /// <summary>Sets the time, in milliseconds since the epoch, at which the character is removed.</summary>
    void SetDeleteTime(int objectId, long deleteTime);

    /// <summary>Removes the character and the items it owns.</summary>
    void Delete(int objectId);
}
