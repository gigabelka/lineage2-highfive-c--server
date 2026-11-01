#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/serverpackets/CharSelectionInfo.java (the removal of a character whose deletion time has passed, in restoreChar) and network/GameClient.java (markToDeleteChar) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Characters;

/// <summary>
/// The characters of an account as the selection screen sees them. A character whose deletion time has passed is removed while the list is read,
/// as the reference does. A deletion sets the time <paramref name="deleteAfterDays"/> ahead, or removes the character at once when that is 0.
/// The clan checks of the reference are not here: the sandbox has no clans, and the reference's check finds no clan for them either.
/// </summary>
public sealed class CharacterList(ICharacterStore store, TimeProvider time, int deleteAfterDays)
{
    private const long MillisPerDay = 86_400_000;

    /// <summary>The characters that remain for the account, in the store's order.</summary>
    public IReadOnlyList<CharacterRecord> Load(string accountName)
    {
        var now = time.GetUtcNow().ToUnixTimeMilliseconds();
        var kept = new List<CharacterRecord>();
        foreach (var record in store.ListByAccount(accountName))
        {
            if (record.DeleteTime > 0 && now > record.DeleteTime)
            {
                store.Delete(record.ObjectId);
                continue;
            }

            kept.Add(record);
        }

        return kept;
    }

    /// <summary>The characters of the account except one, which a freight package may be sent to; the others are in the store's order.</summary>
    public IReadOnlyList<CharacterRecord> LoadOthers(string accountName, int objectId) =>
        Load(accountName).Where(record => record.ObjectId != objectId).ToList();

    /// <summary>Marks a character for deletion, or removes it when the configuration asks for no delay.</summary>
    public void Delete(CharacterRecord record)
    {
        if (deleteAfterDays == 0)
        {
            store.Delete(record.ObjectId);
            return;
        }

        store.SetDeleteTime(record.ObjectId, time.GetUtcNow().ToUnixTimeMilliseconds() + (deleteAfterDays * MillisPerDay));
    }
}
