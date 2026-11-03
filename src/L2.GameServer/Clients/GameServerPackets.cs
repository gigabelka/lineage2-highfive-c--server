#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/ServerPackets.java (the entries used here), network/serverpackets/KeyPacket.java and network/serverpackets/LoginFail.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Network.Packets;
using L2.Network.Transport;

namespace L2.GameServer.Clients;

/// <summary>The reasons of <c>LoginFail</c>. The values are the reference's codes; only the one the handshake sends is named.</summary>
public enum GameLoginFailReason
{
    SystemErrorLoginLater = 1,
}

/// <summary>The opcodes the game server sends.</summary>
internal static class GameServerOpcodes
{
    public const byte Die = 0x00;
    public const byte Revive = 0x01;
    public const byte TeleportToLocation = 0x22;
    public const byte ValidateLocation = 0x79;
    public const byte UserInfo = 0x32;
    public const byte CharInfo = 0x31;
    public const byte NpcInfo = 0x0C;
    public const byte DeleteObject = 0x08;
    public const byte MoveToLocation = 0x2F;
    public const byte StopMove = 0x47;
    public const byte ActionFailed = 0x1F;

    /// <summary>A creature swings at another, with the hit the attack has decided.</summary>
    public const byte Attack = 0x33;

    /// <summary>A creature starts its automatic attack, which the client shows as the stance of a fighter.</summary>
    public const byte AutoAttackStart = 0x25;

    /// <summary>A creature stops its automatic attack.</summary>
    public const byte AutoAttackStop = 0x26;

    /// <summary>An item appears on the ground.</summary>
    public const byte SpawnItem = 0x05;

    /// <summary>An item was dropped by a creature and appears on the ground.</summary>
    public const byte DropItem = 0x16;

    /// <summary>A character picked an item up from the ground.</summary>
    public const byte GetItem = 0x17;
    public const byte StatusUpdate = 0x18;
    public const byte TargetSelected = 0x23;
    public const byte TargetUnselected = 0x24;
    public const byte MyTargetSelected = 0xB9;
    public const byte PetInfo = 0xB2;
    public const byte CharacterSelectionInfo = 0x09;
    public const byte LoginFail = 0x0A;
    public const byte CharacterSelected = 0x0B;
    public const byte NewCharacterSuccess = 0x0D;
    public const byte CharacterCreateSuccess = 0x0F;
    public const byte CharacterCreateFail = 0x10;
    public const byte ServerClose = 0x20;
    public const byte CharacterDeleteSuccess = 0x1D;
    public const byte RestartResponse = 0x71;

    /// <summary>The answer to <c>Logout</c>: the client may close the game.</summary>
    public const byte LeaveWorld = 0x84;
    public const byte ItemList = 0x11;

    /// <summary>The skills the character knows, sent on entry and after a skill is learned or taken away.</summary>
    public const byte SkillList = 0x5F;

    /// <summary>The skills that are still in their reuse delay, with the time left.</summary>
    public const byte SkillCoolTime = 0xC7;

    /// <summary>The items the character may deposit, with the Adena it carries, sent when a warehouse's deposit window opens.</summary>
    public const byte WareHouseDepositList = 0x41;

    /// <summary>The items of the warehouse the character has open.</summary>
    public const byte WareHouseWithdrawalList = 0x42;

    /// <summary>The characters of the account a freight package may be sent to.</summary>
    public const byte PackageToList = 0xC8;

    /// <summary>The items of the character that may be sent as a package, with the Adena it carries.</summary>
    public const byte PackageSendableList = 0xD2;

    /// <summary>A change to the character's items, after an enchant or another use of an item.</summary>
    public const byte InventoryUpdate = 0x21;

    /// <summary>The client is asked to choose the item to enchant with the scroll it used.</summary>
    public const byte ChooseInventoryItem = 0x7C;

    /// <summary>The result of an enchant attempt.</summary>
    public const byte EnchantResult = 0x87;

    /// <summary>The client is asked to open the calculator of the item it used.</summary>
    public const byte ShowCalculator = 0xE2;

    /// <summary>A dice roll is shown at the point the die lands, to the roller and to everyone who can see it.</summary>
    public const byte Dice = 0xDA;

    /// <summary>The hennas the character wears and the bonuses they give.</summary>
    public const byte HennaInfo = 0xE5;

    /// <summary>The information about one henna the character may draw.</summary>
    public const byte HennaItemDrawInfo = 0xE4;

    /// <summary>The hennas the character may draw, with their cost.</summary>
    public const byte HennaEquipList = 0xEE;

    /// <summary>The hennas the character wears, as the list of the ones it may remove.</summary>
    public const byte HennaRemoveList = 0xE6;

    /// <summary>The information about removing one worn henna.</summary>
    public const byte HennaItemRemoveInfo = 0xE7;

    /// <summary>The HTML page a character's window shows, which the administrative commands use for their menus and their messages.</summary>
    public const byte NpcHtmlMessage = 0x19;

    /// <summary>The opcode of the key packet. The reference's name for it is <c>VersionCheck</c>.</summary>
    public const byte VersionCheck = 0x2E;

    /// <summary>The opcode that opens a second-level server packet, such as the second password's.</summary>
    public const byte Extended = 0xFE;

    public const byte SsqInfo = 0x73;
}

/// <summary>
/// The reply to <c>ProtocolVersion</c>, sent with the opcode <c>VersionCheck</c>. It carries one byte that is 1 when the revision is allowed, the
/// eight key bytes, the encryption flag, the server id, one byte and a zero word. The flag is written as 0: the game cipher is not wired in this
/// build, and the host refuses to start with <c>PacketEncryption</c> set.
/// </summary>
internal sealed class KeyPacket(byte[] key, bool accepted, int serverId) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.VersionCheck);
        writer.WriteByte(accepted ? (byte)1 : (byte)0);
        writer.WriteBytes(key);
        writer.WriteInt32(0);
        writer.WriteInt32(serverId);
        writer.WriteByte(1);
        writer.WriteInt32(0);
        return true;
    }
}

/// <summary>The refusal of a login. It is sent before the connection closes, and the reference's <c>LoginFail</c> does not close by itself.</summary>
internal sealed class LoginFailPacket(GameLoginFailReason reason) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.LoginFail);
        writer.WriteInt32((int)reason);
        return true;
    }
}
