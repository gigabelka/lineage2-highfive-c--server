#nullable enable
// Ported from L2J Mobius CT 2.6, sendItemList and updateUserInfo of java/org/l2jmobius/gameserver/entity/actor/Player.java, the Revive, Die, ItemList,
// UserInfo and TeleportToLocation packets, and the enchant's ChooseInventoryItem, EnchantResult, InventoryUpdate and extended results (MIT,
// Copyright (c) 2013 L2jMobius).
// The NpcHtmlMessage packet of the reference is GPL (see PLAN.md, Licensing); only its wire layout is used here, which is the layout the client reads.
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.World;
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// The notifications of a character that a game client drives: the page of an administrative command, the messages that answer one, the item list, the
/// character's own info, a teleport, a revival and a death. A character without a client has no notifier, and nothing here is sent to one that is gone.
/// </summary>
internal sealed class GameClientNotifier(GameClient client, Player player, ExperienceTable experience, Data.ElementalAttributeData elementals) : IPlayerNotifier
{
    public void SendHtml(string html) => client.WritePacket(new NpcHtmlMessagePacket(html));

    /// <summary>
    /// A short line of text, as the reference's <c>sendSysMessage</c> sends a system message. The port has no system-message packet, so the line is a page
    /// of its own; the difference is recorded in <c>docs/administration.md</c>.
    /// </summary>
    public void SendMessage(string message) => SendHtml($"<html><body><center>{Escape(message)}</center></body></html>");

    public void SendItems() => client.WritePacket(new ItemListPacket(player.Inventory.Items, showWindow: true));

    public void SendUserInfo() => client.WritePacket(new UserInfoPacket(player, experience));

    public void SeeObject(WorldObject obj)
    {
        switch (obj)
        {
            case Player other:
                client.WritePacket(new CharInfoPacket(other));
                break;
            case Npc npc:
                client.WritePacket(new NpcInfoPacket(npc, npc is Attackable));
                break;
            case Servitor servitor when servitor.Owner == player:
                client.WritePacket(new PetInfoPacket(servitor));
                break;
            case Servitor servitor:
                client.WritePacket(new SummonInfoPacket(servitor));
                break;
            case GroundItem item:
                client.WritePacket(item.DropperObjectId != 0
                    ? new DropItemPacket(item, item.DropperObjectId)
                    : new SpawnItemPacket(item));
                break;
        }
    }

    public void ForgetObject(WorldObject obj)
    {
        if (obj is Player or Npc or Summon or GroundItem)
        {
            client.WritePacket(new DeleteObjectPacket(obj.ObjectId));
        }
    }

    public void SeeItemPicked(GroundItem item, int playerObjectId) =>
        client.WritePacket(new GetItemPacket(item, playerObjectId));

    public void SeeMove(Creature creature, int destinationX, int destinationY, int destinationZ) =>
        client.WritePacket(new CreatureMoveToLocationPacket(creature, destinationX, destinationY, destinationZ));

    public void SeeStop(Creature creature) => client.WritePacket(new CreatureStopMovePacket(creature));

    public void SeeAttack(Creature attacker, Creature target, int damage, int flags) =>
        client.WritePacket(new AttackPacket(attacker, target, damage, (byte)flags));

    public void SeeAutoAttackStart(Creature creature) => client.WritePacket(new AutoAttackStartPacket(creature.ObjectId));

    public void SeeAutoAttackStop(Creature creature) => client.WritePacket(new AutoAttackStopPacket(creature.ObjectId));

    public void SendActionFailed() => client.WritePacket(new ActionFailedPacket());

    public void SendMyTargetSelected(Creature target, int levelDifference) =>
        client.WritePacket(new MyTargetSelectedPacket(target.ObjectId, levelDifference));

    public void SendValidateLocation(WorldObject obj) => client.WritePacket(new ValidateLocationPacket(obj.ObjectId, obj.Position));

    public void SendStatus(Creature target) => client.WritePacket(new StatusUpdatePacket(target));

    public void SeeTargetSelected(Player selector, WorldObject target) =>
        client.WritePacket(new TargetSelectedPacket(selector.ObjectId, target.ObjectId, selector.X, selector.Y, selector.Z));

    public void SeeTargetUnselected(Creature who) => client.WritePacket(new TargetUnselectedPacket(who.ObjectId, who.X, who.Y, who.Z));

    public void SendSkillList() => client.WritePacket(new SkillListPacket(player));

    public void SendEnchantChoice(int scrollItemId) => client.WritePacket(new ChooseInventoryItemPacket(scrollItemId));

    public void SendEnchantTargetResult(int objectId) => client.WritePacket(new ExPutEnchantTargetItemResultPacket(objectId));

    public void SendEnchantSupportResult(int objectId) => client.WritePacket(new ExPutEnchantSupportItemResultPacket(objectId));

    public void SendEnchantResult(EnchantResultCode code) => client.WritePacket(new EnchantResultPacket(code));

    public void SendCalculator(int calculatorId) => client.WritePacket(new ShowCalculatorPacket(calculatorId));

    public void SendDice(int objectId, int itemId, int number, int x, int y, int z) =>
        client.WritePacket(new DicePacket(objectId, itemId, number, x, y, z));

    public void SendSharedGroupReuse(int itemId, int group, long remainingMs, int reuseMs) =>
        client.WritePacket(new ExUseSharedGroupItemPacket(itemId, group, remainingMs, reuseMs));

    public bool CanRollDice() => client.CanRollDice();

    public void SendAttributeEnchantChoice(ItemInstance stone) =>
        client.WritePacket(new ExChooseInventoryAttributeItemPacket(
            stone.ItemId,
            elementals.ElementOf(stone.ItemId),
            elementals.Find(stone.ItemId)?.Type.MaxLevel() ?? 0));

    public void SendAttributeEnchantResult(int powerToAdd) => client.WritePacket(new ExAttributeEnchantResultPacket(powerToAdd));

    public void SendItemChanges(IReadOnlyList<ItemUpdate> changes)
    {
        if (changes.Count > 0)
        {
            client.WritePacket(new InventoryUpdatePacket(changes));
        }
    }

    public void SendWarehouseDepositList(int warehouseType, IReadOnlyList<ItemInstance> items) =>
        client.WritePacket(new WarehouseListPacket(isDeposit: true, warehouseType, player.Adena, items));

    public void SendWarehouseWithdrawalList(int warehouseType, IReadOnlyList<ItemInstance> items) =>
        client.WritePacket(new WarehouseListPacket(isDeposit: false, warehouseType, player.Adena, items));

    public void SendPackageRecipientList(IReadOnlyList<(int ObjectId, string Name)> recipients) =>
        client.WritePacket(new PackageToListPacket(recipients));

    public void SendPackageSendableList(int recipientObjectId, long adena, IReadOnlyList<ItemInstance> items) =>
        client.WritePacket(new PackageSendableListPacket(recipientObjectId, adena, items));

    public void SendAttributeReleaseWindow(IReadOnlyList<ItemInstance> items) =>
        client.WritePacket(new ExShowBaseAttributeCancelWindowPacket(items));

    public void SendAttributeReleaseResult(int objectId, int element) =>
        client.WritePacket(new ExBaseAttributeCancelResultPacket(objectId, element));

    public void SendHennaEquipList(IReadOnlyList<Data.Henna> hennas) => client.WritePacket(new HennaEquipListPacket(player, hennas));

    public void SendTeleport(int x, int y, int z, int heading) =>
        client.WritePacket(new TeleportToLocationPacket(player.ObjectId, x, y, z, heading));

    public void SendRevive() => client.WritePacket(new RevivePacket(player.ObjectId));

    public void SendDie(bool canTeleport) => client.WritePacket(new DiePacket(player.ObjectId, canTeleport));

    /// <summary>Closes the connection. The disconnect takes the character out of the world and saves it, as any other disconnect does.</summary>
    public void Disconnect() => client.Disconnect();

    private static string Escape(string text) => text
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal);
}

/// <summary>
/// The HTML page a character's window shows. The reference writes the object id of the NPC the page belongs to, its text and the item the page is about;
/// an administrative page has neither an NPC nor an item, so both are zero.
/// </summary>
internal sealed class NpcHtmlMessagePacket(string html, int npcObjectId = 0, int itemId = 0) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.NpcHtmlMessage);
        writer.WriteInt32(npcObjectId);
        writer.WriteStringZ(html);
        writer.WriteInt32(itemId);
        return true;
    }
}
