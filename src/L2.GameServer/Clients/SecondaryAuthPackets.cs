#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/{RequestEx2ndPasswordCheck,RequestEx2ndPasswordVerify,
// RequestEx2ndPasswordReq}.java and network/serverpackets/{Ex2ndPasswordCheck,Ex2ndPasswordVerify,Ex2ndPasswordAck}.java (GPL, Copyright (c) 2013
// L2jMobius; see PLAN.md, Licensing).
// See NOTICE in the repository root.
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>The second-level ids of the extended client packets the port reads.</summary>
internal static class ExtendedGameClientOpcodes
{
    public const ushort RequestEx2ndPasswordCheck = 0x93;
    public const ushort RequestEx2ndPasswordVerify = 0x94;
    public const ushort RequestEx2ndPasswordReq = 0x95;

    /// <summary>The client chose the item to enchant with the scroll it used.</summary>
    public const ushort RequestExTryToPutEnchantTargetItem = 0x4C;

    /// <summary>The client chose the support item of the enchant.</summary>
    public const ushort RequestExTryToPutEnchantSupportItem = 0x4D;

    /// <summary>The client cancels the enchant it started with a scroll.</summary>
    public const ushort RequestExCancelEnchantItem = 0x4E;

    /// <summary>The client asks for the elemental attribute of the item it chose with a stone.</summary>
    public const ushort RequestExEnchantItemAttribute = 0x35;

    /// <summary>The client asks to take an elemental attribute off an item, paying the window's price.</summary>
    public const ushort RequestExRemoveItemAttribute = 0x23;

    /// <summary>The client asks for the castles of the manor window.</summary>
    public const ushort RequestManorList = 0x01;

    /// <summary>The client asks for the key bindings the server stored.</summary>
    public const ushort RequestKeyMapping = 0x21;

    /// <summary>The client reports the order of the items in its bag.</summary>
    public const ushort RequestSaveInventoryOrder = 0x24;

    /// <summary>The client asks for the fortresses of the siege window.</summary>
    public const ushort RequestAllFortressInfo = 0x3D;
}

/// <summary>The second-level ids of the extended server packets the port writes.</summary>
internal static class ExtendedGameServerOpcodes
{
    public const ushort Ex2ndPasswordCheck = 0xE5;
    public const ushort Ex2ndPasswordVerify = 0xE6;
    public const ushort Ex2ndPasswordAck = 0xE7;

    /// <summary>The answer to choosing the item to enchant: the item's object id, or zero for a refusal.</summary>
    public const ushort ExPutEnchantTargetItemResult = 0x81;

    /// <summary>The answer to choosing the support item: its object id, or zero for a refusal.</summary>
    public const ushort ExPutEnchantSupportItemResult = 0x82;

    /// <summary>The power the attribute enchant added to the item.</summary>
    public const ushort ExAttributeEnchantResult = 0x61;

    /// <summary>The elemental stone's element and level, shown while the client chooses the item to raise.</summary>
    public const ushort ExChooseInventoryAttributeItem = 0x62;

    /// <summary>The items whose elemental attribute the character may release, with the price of each.</summary>
    public const ushort ExShowBaseAttributeCancelWindow = 0x74;

    /// <summary>The answer to the release of one attribute of an item.</summary>
    public const ushort ExBaseAttributeCancelResult = 0x75;

    /// <summary>The time an item stays disabled by its reuse delay or by its shared group.</summary>
    public const ushort ExUseSharedGroupItem = 0x4A;

    /// <summary>The castles of the manor window.</summary>
    public const ushort ExSendManorList = 0x22;

    /// <summary>The key bindings the server stored for the character.</summary>
    public const ushort ExUiSetting = 0x70;

    /// <summary>The fortresses of the siege window.</summary>
    public const ushort ExShowFortressInfo = 0x15;
}

/// <summary>
/// The client asks for the second-password dialog. The reference answers with the OK window when the feature is off or the account already answered.
/// </summary>
internal sealed class RequestEx2ndPasswordCheckPacket : ReadablePacket<GameClient>
{
    public override bool Read(ref PacketReader reader) => true;

    public override void Run() => Owner.SecondaryAuthCheck();
}

/// <summary>The client answers the second password. The reference checks it and answers with <c>Ex2ndPasswordVerify</c>.</summary>
internal sealed class RequestEx2ndPasswordVerifyPacket : ReadablePacket<GameClient>
{
    private string _password = string.Empty;

    public override bool Read(ref PacketReader reader)
    {
        _password = reader.ReadStringZ();
        return true;
    }

    public override void Run() => Owner.SecondaryAuthVerify(_password);
}

/// <summary>
/// The client saves a first password, or changes the existing one. The first byte is 0 for a save and 2 for a change; a change carries the old password and
/// then the new one, as the reference reads them.
/// </summary>
internal sealed class RequestEx2ndPasswordReqPacket : ReadablePacket<GameClient>
{
    private int _changePassword;
    private string _password = string.Empty;
    private string? _newPassword;

    public override bool Read(ref PacketReader reader)
    {
        _changePassword = reader.ReadByte();
        _password = reader.ReadStringZ();
        _newPassword = _changePassword == 2 ? reader.ReadStringZ() : null;
        return true;
    }

    public override void Run() => Owner.SecondaryAuthRequest(_changePassword, _password, _newPassword);
}

/// <summary>The dialog the client shows: a new password, the password, or none.</summary>
internal sealed class Ex2ndPasswordCheckPacket(int windowType) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Extended);
        writer.WriteInt16((short)ExtendedGameServerOpcodes.Ex2ndPasswordCheck);
        writer.WriteInt32(windowType);
        writer.WriteInt32(0);
        return true;
    }
}

/// <summary>The answer to an attempt: right, wrong with the count, or the ban.</summary>
internal sealed class Ex2ndPasswordVerifyPacket(int mode, int wrongAttempts) : WritablePacket<GameClient>
{
    public const int PasswordOk = 0;
    public const int PasswordWrong = 1;
    public const int PasswordBan = 2;

    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Extended);
        writer.WriteInt16((short)ExtendedGameServerOpcodes.Ex2ndPasswordVerify);
        writer.WriteInt32(mode);
        writer.WriteInt32(wrongAttempts);
        return true;
    }
}

/// <summary>The answer to a save or a change: accepted, or a pattern the client refuses.</summary>
internal sealed class Ex2ndPasswordAckPacket(int response) : WritablePacket<GameClient>
{
    public const int Success = 0;
    public const int WrongPattern = 1;

    protected override bool Write(GameClient client, PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Extended);
        writer.WriteInt16((short)ExtendedGameServerOpcodes.Ex2ndPasswordAck);
        writer.WriteByte(0);
        writer.WriteInt32(response == WrongPattern ? 1 : 0);
        writer.WriteInt32(0);
        return true;
    }
}
