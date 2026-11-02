#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Player.java (the load of a character, and storeCharBase for its save) and network/clientpackets/EnterWorld.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Items;
using L2.GameServer.Skills;
using L2.GameServer.World;

namespace L2.GameServer.Characters;

/// <summary>
/// Turns a selected character into a <see cref="Player"/>, and writes it back when it leaves the world. The load reads the character's items and
/// resolves each one's template, restores the skills it learned, and teaches it the skills its class tree gives it, as the reference's <c>Player.load</c>
/// does. A class with no template, or an item that the datapack does not hold, fails the load with a message that names it; the client is then
/// disconnected rather than entered with a partial character. A character's items, skills, hennas and servitor are written back with its place and vitals.
/// </summary>
/// <param name="nextObjectId">The source of object ids for the items a character is given while it plays, such as an agent's grants. Null when none is needed.</param>
/// <param name="learn">
/// The skill-learning settings of <c>Player.ini</c>. The shipped ones when none are given, which teaches the automatically learned skills only.
/// </param>
public sealed class CharacterLoader(ICharacterStore store, GameData data, WorldRegistry world, Func<int>? nextObjectId = null, SkillLearnSettings? learn = null)
{
    private readonly SkillLearnSettings _learn = learn ?? SkillLearnSettings.Shipped;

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
            EnchantHpBonuses = data.EnchantHpBonuses,
        };
        var player = new Player(world, record, template, data.LevelUps, inventory);
        player.RestoreContainers(
            store.ListContainerItems(record.ObjectId, ItemLocation.Warehouse).Select(stored => ToInstance(record.ObjectId, stored)),
            store.ListContainerItems(record.ObjectId, ItemLocation.Freight).Select(stored => ToInstance(record.ObjectId, stored)));
        player.RestoreHennas(store.ListHennas(record.ObjectId)
            .Select(stored => (stored.Slot, Henna: data.Registries.Hennas.Find(stored.SymbolId)))
            .Where(pair => pair.Henna is not null)
            .Select(pair => (pair.Slot, pair.Henna!)));
        RestoreItemReuse(player);
        RestoreSkills(player);
        RewardSkills(player);
        return player;
    }

    /// <summary>
    /// Writes the place, the vitals, the items, the learned skills, the hennas and the servitor of a player that leaves the world. A servitor that is alive and has time left is
    /// stored, so that it comes back with the character; otherwise the store keeps nothing for the character.
    /// </summary>
    public void Save(Player player)
    {
        store.SaveState(new CharacterState(
            player.ObjectId,
            player.X,
            player.Y,
            player.Z,
            player.CurrentHp,
            player.CurrentMp,
            player.CurrentCp,
            player.MaxHp,
            player.MaxMp,
            player.MaxCp,
            player.Level,
            player.Exp,
            player.Sp,
            player.AccessLevel,
            player.Karma,
            player.PkKills,
            player.PvpKills,
            player.Title,
            player.ClassId,
            player.BaseClassId,
            player.IsNoble));
        store.SaveItems(player.ObjectId, ToStored(player.Inventory.Items));
        store.SaveSkills(
            player.ObjectId,
            player.LearnedSkills
                .OrderBy(skill => skill.Id)
                .Select(skill => new StoredSkill(skill.Id, skill.Level))
                .ToList());
        store.SaveContainerItems(player.ObjectId, ItemLocation.Warehouse, ToStored(player.Warehouse.Items));
        store.SaveContainerItems(player.ObjectId, ItemLocation.Freight, ToStored(player.Freight.Items));
        store.SaveItemReuse(
            player.ObjectId,
            player.ItemReuseToSave()
                .Select(entry => new StoredItemReuse(
                    entry.Stamp.ItemId,
                    entry.Stamp.ItemObjectId,
                    entry.Stamp.ReuseMs,
                    entry.EndSystemTimeMs))
                .ToList());
        store.SaveHennas(
            player.ObjectId,
            player.HennaSlots
                .Select((henna, index) => henna is null ? null : new StoredHenna(index + 1, henna.DyeId))
                .OfType<StoredHenna>()
                .ToList());
        if (player.Summon is Servitor { IsDead: false, LifeTimeRemainingMs: > 0 } servitor)
        {
            store.SaveSummon(
                player.ObjectId,
                new StoredSummon(servitor.ReferenceSkillId, (int)Math.Round(servitor.CurrentHp), (int)Math.Round(servitor.CurrentMp), servitor.LifeTimeRemainingMs));
        }
        else
        {
            store.RemoveSummon(player.ObjectId);
        }
    }

    /// <summary>
    /// Teaches the character the skills the store holds for it, as the reference's <c>restoreSkills</c> does. A skill the datapack no longer holds is left
    /// out and is gone from the next save, since the port writes the learned skills as they are rather than one row at a time.
    /// </summary>
    private void RestoreSkills(Player player)
    {
        foreach (var stored in store.ListSkills(player.ObjectId))
        {
            if (world.SkillTable.Find(stored.SkillId, stored.SkillLevel) is { } skill)
            {
                player.LearnSkill(skill);
            }
        }
    }

    /// <summary>
    /// Gives the character the skills its class tree offers at its level, as the reference's <c>rewardSkills</c> does at load: the automatically learned
    /// ones, and every trainable one when <c>AutoLearnSkills</c> is on.
    /// </summary>
    private void RewardSkills(Player player)
    {
        if (_learn.AutoLearnSkills)
        {
            ClassSkillLearning.LearnClassSkills(player, data.Registries.ClassSkillTrees, world.SkillTable);
        }
        else
        {
            ClassSkillLearning.LearnAutoGetSkills(player, data.Registries.ClassSkillTrees, world.SkillTable);
        }
    }

    /// <summary>
    /// Restores the item reuse delays the store holds for a character whose items are loaded. The item is looked for in the inventory first and then in the
    /// warehouse, as the reference looks for it; a delay whose item is gone, or whose item no longer has one, is dropped.
    /// </summary>
    private void RestoreItemReuse(Player player)
    {
        foreach (var stored in store.ListItemReuse(player.ObjectId))
        {
            var item = player.Inventory.Items.FirstOrDefault(candidate => candidate.ItemId == stored.ItemId)
                ?? player.Warehouse.Items.FirstOrDefault(candidate => candidate.ItemId == stored.ItemId);
            if (item is null || item.Template.ReuseDelayMs <= 0)
            {
                continue;
            }

            player.RestoreItemTimeStamp(item, stored.ReuseDelay, stored.SystemTime);
        }
    }

    /// <summary>
    /// The freight of a character that is not in the world, as the rows the store holds. A package the character sends to an offline character of its
    /// account is moved into this container and written back with <see cref="SaveFreight"/>.
    /// </summary>
    public IReadOnlyList<ItemInstance> LoadFreight(int ownerId) =>
        store.ListContainerItems(ownerId, ItemLocation.Freight).Select(stored => ToInstance(ownerId, stored)).ToList();

    /// <summary>Replaces the freight rows of a character that is not in the world, after a package was moved into its container.</summary>
    public void SaveFreight(int ownerId, IReadOnlyList<ItemInstance> items) =>
        store.SaveContainerItems(ownerId, ItemLocation.Freight, ToStored(items));

    /// <summary>
    /// Brings back the servitor a character had out when it was saved, and puts it beside the character. The character must be in the world already. The
    /// servitor comes back with the vitals and the time it had; a stored servitor whose skill the character no longer knows is forgotten.
    /// </summary>
    public void RestoreSummon(Player player)
    {
        if (player.Summon is not null || store.FindSummon(player.ObjectId) is not { } stored)
        {
            return;
        }

        var skill = world.SkillTable.Find(stored.SummonSkillId, player.SkillLevel(stored.SummonSkillId));
        skill?.EnsureEffects();
        var effect = skill?.GetEffects(EffectScope.General).OfType<SummonEffect>().FirstOrDefault();
        if (skill is null || effect is null || world.Npcs.Find(effect.NpcId) is not { } template)
        {
            store.RemoveSummon(player.ObjectId);
            return;
        }

        var servitor = effect.MakeServitor(world, player, template, skill.Id);
        servitor.Restore(stored.CurHp, stored.CurMp, stored.LifeTimeMs);
        player.Summon = servitor;
        var (x, y, z) = Summon.PlaceNear(player);
        servitor.SetHeading(player.Heading);
        servitor.SpawnMe(x, y, z, player.InstanceId);
        servitor.FollowOwner();
    }

    private ItemInstance ToInstance(int ownerId, StoredItem stored)
    {
        var template = data.Items.Find(stored.ItemId)
            ?? throw new InvalidDataException($"Item {stored.ItemId} of character {ownerId} is not in the datapack.");
        var item = new ItemInstance(stored.ObjectId, template, stored.Count, stored.EnchantLevel, stored.Location, stored.Slot);
        foreach (var elemental in stored.Elements)
        {
            item.SetElement(elemental.Element, elemental.Value);
        }

        return item;
    }

    /// <summary>The stored rows of a container, as the store writes them, with the elemental attributes of each item.</summary>
    private static List<StoredItem> ToStored(IReadOnlyList<ItemInstance> items) =>
        items
            .Select(item => new StoredItem(
                item.ObjectId,
                item.ItemId,
                item.Count,
                item.EnchantLevel,
                item.Location,
                item.Slot,
                item.Elementals.Select(elemental => new StoredElement(elemental.Element, elemental.Value)).ToList()))
            .ToList();
}
