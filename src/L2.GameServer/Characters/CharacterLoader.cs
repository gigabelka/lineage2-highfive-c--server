#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Player.java (the load of a character, and storeCharBase for its save) and network/clientpackets/EnterWorld.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.World;

namespace L2.GameServer.Characters;

/// <summary>
/// Turns a selected character into a <see cref="Player"/>, and writes it back when it leaves the world. The load reads the character's items and
/// resolves each one's template. A class with no template, or an item that the datapack does not hold, fails the load with a message that names it;
/// the client is then disconnected rather than entered with a partial character. A character's items are written back with its place and vitals.
/// </summary>
/// <param name="nextObjectId">The source of object ids for the items a character is given while it plays, such as an agent's grants. Null when none is needed.</param>
public sealed class CharacterLoader(ICharacterStore store, GameData data, WorldRegistry world, Func<int>? nextObjectId = null)
{
    /// <summary>The character as a player, not yet placed in the world.</summary>
    /// <exception cref="InvalidDataException">The class or an item of the character is not in the datapack.</exception>
    public Player Load(CharacterRecord record)
    {
        var template = data.Templates.Find(record.ClassId)
            ?? throw new InvalidDataException($"Class {record.ClassId} of character {record.ObjectId} has no template in the datapack.");
        var items = store.ListItems(record.ObjectId).Select(stored => ToInstance(record.ObjectId, stored)).ToList();
        var inventory = new PlayerInventory(items, nextObjectId)
        {
            ArmorSets = data.Registries.ArmorSets.All.Select(ArmorSetRules.From).ToList(),
        };
        return new Player(world, record, template, data.LevelUps, inventory);
    }

    /// <summary>Writes the place, the vitals and the items of a player that leaves the world.</summary>
    public void Save(Player player)
    {
        store.SaveState(new CharacterState(
            player.ObjectId,
            player.X,
            player.Y,
            player.Z,
            player.CurrentHp,
            player.CurrentMp,
            player.CurrentCp));
        store.SaveItems(
            player.ObjectId,
            player.Inventory.Items
                .Select(item => new StoredItem(item.ObjectId, item.ItemId, item.Count, item.EnchantLevel, item.Location, item.Slot))
                .ToList());
    }

    private ItemInstance ToInstance(int ownerId, StoredItem stored)
    {
        var template = data.Items.Find(stored.ItemId)
            ?? throw new InvalidDataException($"Item {stored.ItemId} of character {ownerId} is not in the datapack.");
        return new ItemInstance(stored.ObjectId, template, stored.Count, stored.EnchantLevel, stored.Location, stored.Slot);
    }
}
