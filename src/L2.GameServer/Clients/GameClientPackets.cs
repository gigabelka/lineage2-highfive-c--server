#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/ClientPackets.java (the entries used here), network/clientpackets/ProtocolVersion.java, network/clientpackets/AuthLogin.java, network/clientpackets/RequestRestart.java and network/clientpackets/Logout.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Network.Packets;
using L2.Network.Transport;

namespace L2.GameServer.Clients;

/// <summary>The opcodes the client sends. <see cref="Extended"/> opens the second level of the table.</summary>
internal static class GameClientOpcodes
{
    public const byte Extended = 0xD0;
    public const byte Logout = 0x00;
    public const byte ProtocolVersion = 0x0E;
    public const byte CharacterCreate = 0x0C;
    public const byte CharacterDelete = 0x0D;
    public const byte EnterWorld = 0x11;
    public const byte CharacterSelect = 0x12;
    public const byte RequestRestart = 0x57;
    public const byte RequestRestartPoint = 0x7D;
    public const byte MoveToLocation = 0x0F;
    public const byte Action = 0x04;
    public const byte RequestTargetCanceld = 0x48;
    public const byte UseItem = 0x19;
    public const byte SendWareHouseDepositList = 0x3B;
    public const byte SendWareHouseWithDrawList = 0x3C;
    public const byte RequestPackageSendableItemList = 0xA7;
    public const byte RequestPackageSend = 0xA8;
    public const byte RequestEnchantItem = 0x5F;
    public const byte RequestHennaEquip = 0x6F;
    public const byte RequestHennaRemoveList = 0x70;
    public const byte RequestHennaItemRemoveInfo = 0x71;
    public const byte RequestHennaRemove = 0x72;
    public const byte ValidatePosition = 0x59;
    public const byte RequestHennaItemList = 0xC3;
    public const byte RequestHennaItemInfo = 0xC4;
    public const byte NewCharacter = 0x13;
    public const byte AuthLogin = 0x2B;
    public const byte RequestBypassToServer = 0x23;
    public const byte Say2 = 0x49;
    public const byte SendBypassBuildCmd = 0x74;
    public const byte RequestSkillCoolTime = 0xA6;
}

/// <summary>One row of the dispatch table: the state the packet is allowed in, the factory of the packet, and a second state it is allowed in, if any.</summary>
internal sealed record GameClientPacketEntry(GameClientState State, Func<ReadablePacket<GameClient>> Create, GameClientState? AlsoIn = null);

/// <summary>
/// The dispatch table. The first level is the opcode byte. <c>0xD0</c> opens a second level keyed by the <c>u16</c> that follows it. A packet that
/// is not in the table, or that comes in a state that does not allow it, is ignored and logged once. The reference's third level, <c>0x51</c>
/// with an <c>i32</c> sub-id for the bookmarks, comes with the first packet of the enter-world set that needs it.
/// </summary>
internal static class GameClientPackets
{
    public static readonly IReadOnlyDictionary<byte, GameClientPacketEntry> Standard = new Dictionary<byte, GameClientPacketEntry>
    {
        [GameClientOpcodes.ProtocolVersion] = new(GameClientState.Connected, () => new ProtocolVersionPacket()),
        [GameClientOpcodes.AuthLogin] = new(GameClientState.Connected, () => new AuthLoginPacket()),
        [GameClientOpcodes.NewCharacter] = new(GameClientState.Authenticated, () => new NewCharacterPacket()),
        [GameClientOpcodes.CharacterCreate] = new(GameClientState.Authenticated, () => new CharacterCreatePacket()),
        [GameClientOpcodes.CharacterSelect] = new(GameClientState.Authenticated, () => new CharacterSelectPacket()),
        [GameClientOpcodes.CharacterDelete] = new(GameClientState.Authenticated, () => new CharacterDeletePacket()),
        [GameClientOpcodes.EnterWorld] = new(GameClientState.Entering, () => new EnterWorldPacket()),
        [GameClientOpcodes.Logout] = new(GameClientState.InGame, () => new LogoutPacket()),
        [GameClientOpcodes.RequestRestart] = new(GameClientState.InGame, () => new RequestRestartPacket()),
        [GameClientOpcodes.RequestRestartPoint] = new(GameClientState.InGame, () => new RequestRestartPointPacket()),
        [GameClientOpcodes.MoveToLocation] = new(GameClientState.InGame, () => new MoveToLocationPacket()),
        [GameClientOpcodes.Action] = new(GameClientState.InGame, () => new ActionPacket()),
        [GameClientOpcodes.RequestTargetCanceld] = new(GameClientState.InGame, () => new RequestTargetCanceldPacket()),
        [GameClientOpcodes.UseItem] = new(GameClientState.InGame, () => new UseItemPacket()),
        [GameClientOpcodes.SendWareHouseDepositList] = new(GameClientState.InGame, () => new SendWareHouseDepositListPacket()),
        [GameClientOpcodes.SendWareHouseWithDrawList] = new(GameClientState.InGame, () => new SendWareHouseWithDrawListPacket()),
        [GameClientOpcodes.RequestPackageSendableItemList] = new(GameClientState.InGame, () => new RequestPackageSendableItemListPacket()),
        [GameClientOpcodes.RequestPackageSend] = new(GameClientState.InGame, () => new RequestPackageSendPacket()),
        [GameClientOpcodes.RequestEnchantItem] = new(GameClientState.InGame, () => new RequestEnchantItemPacket()),
        [GameClientOpcodes.RequestHennaEquip] = new(GameClientState.InGame, () => new RequestHennaEquipPacket()),
        [GameClientOpcodes.RequestHennaRemoveList] = new(GameClientState.InGame, () => new RequestHennaRemoveListPacket()),
        [GameClientOpcodes.RequestHennaItemRemoveInfo] = new(GameClientState.InGame, () => new RequestHennaItemRemoveInfoPacket()),
        [GameClientOpcodes.RequestHennaRemove] = new(GameClientState.InGame, () => new RequestHennaRemovePacket()),
        [GameClientOpcodes.RequestHennaItemList] = new(GameClientState.InGame, () => new RequestHennaItemListPacket()),
        [GameClientOpcodes.RequestHennaItemInfo] = new(GameClientState.InGame, () => new RequestHennaItemInfoPacket()),
        [GameClientOpcodes.ValidatePosition] = new(GameClientState.InGame, () => new ValidatePositionPacket()),
        [GameClientOpcodes.SendBypassBuildCmd] = new(GameClientState.InGame, () => new SendBypassBuildCmdPacket()),
        [GameClientOpcodes.RequestBypassToServer] = new(GameClientState.InGame, () => new BypassToServerPacket()),
        [GameClientOpcodes.Say2] = new(GameClientState.InGame, () => new Say2Packet()),
        [GameClientOpcodes.RequestSkillCoolTime] = new(GameClientState.InGame, () => new RequestSkillCoolTimePacket()),
    };

    /// <summary>The extended packets the port reads: the second password of the character selection, the enchants and the window requests of the world.</summary>
    public static readonly IReadOnlyDictionary<ushort, GameClientPacketEntry> Extended = new Dictionary<ushort, GameClientPacketEntry>
    {
        [ExtendedGameClientOpcodes.RequestEx2ndPasswordCheck] = new(GameClientState.Authenticated, () => new RequestEx2ndPasswordCheckPacket()),
        [ExtendedGameClientOpcodes.RequestEx2ndPasswordVerify] = new(GameClientState.Authenticated, () => new RequestEx2ndPasswordVerifyPacket()),
        [ExtendedGameClientOpcodes.RequestEx2ndPasswordReq] = new(GameClientState.Authenticated, () => new RequestEx2ndPasswordReqPacket()),
        [ExtendedGameClientOpcodes.RequestExTryToPutEnchantTargetItem] = new(GameClientState.InGame, () => new RequestExTryToPutEnchantTargetItemPacket()),
        [ExtendedGameClientOpcodes.RequestExTryToPutEnchantSupportItem] = new(GameClientState.InGame, () => new RequestExTryToPutEnchantSupportItemPacket()),
        [ExtendedGameClientOpcodes.RequestExCancelEnchantItem] = new(GameClientState.InGame, () => new RequestExCancelEnchantItemPacket()),
        [ExtendedGameClientOpcodes.RequestExEnchantItemAttribute] = new(GameClientState.InGame, () => new RequestExEnchantItemAttributePacket()),
        [ExtendedGameClientOpcodes.RequestExRemoveItemAttribute] = new(GameClientState.InGame, () => new RequestExRemoveItemAttributePacket()),
        // The client sends these three right after the character selection, before the enter-world packet, and again once it is in the world. Their
        // replies do not depend on the character, so both states are answered.
        [ExtendedGameClientOpcodes.RequestManorList] = new(GameClientState.InGame, () => new RequestManorListPacket(), GameClientState.Entering),
        [ExtendedGameClientOpcodes.RequestKeyMapping] = new(GameClientState.InGame, () => new RequestKeyMappingPacket(), GameClientState.Entering),
        [ExtendedGameClientOpcodes.RequestSaveInventoryOrder] = new(GameClientState.InGame, () => new RequestSaveInventoryOrderPacket()),
        [ExtendedGameClientOpcodes.RequestAllFortressInfo] = new(GameClientState.InGame, () => new RequestAllFortressInfoPacket(), GameClientState.Entering),
    };
}

/// <summary>
/// The first packet of a client: the protocol revision it speaks. The reply is the key packet, which says whether the revision is allowed. The
/// revision <c>-2</c> is a ping from a newer client build, and the reference closes that connection at once.
/// </summary>
internal sealed class ProtocolVersionPacket : ReadablePacket<GameClient>
{
    private const int PingRevision = -2;
    private int _revision;

    public override bool Read(ref PacketReader reader)
    {
        // A payload too short for the value is read as revision 0, which is refused, as in the reference.
        _revision = reader.Remaining >= sizeof(int) ? reader.ReadInt32() : 0;
        return true;
    }

    public override void Run()
    {
        if (_revision == PingRevision)
        {
            Owner.Disconnect();
            return;
        }

        var serverId = Owner.Services.Link.ServerId;
        if (!Owner.Services.Config.ProtocolRevisions.Contains(_revision))
        {
            Owner.ProtocolOk = false;
            Owner.Close(new KeyPacket(Owner.Key, accepted: false, serverId));
            return;
        }

        Owner.ProtocolVersion = _revision;
        Owner.ProtocolOk = true;
        Owner.WritePacket(new KeyPacket(Owner.Key, accepted: true, serverId));
    }
}

/// <summary>
/// The login and the four keys of the play request. The name is lower-cased. The keys come in the reference's order: the second play key, the
/// first play key, then the two login keys. The check itself is asked of the login half, and the client waits for its answer.
/// </summary>
internal sealed class AuthLoginPacket : ReadablePacket<GameClient>
{
    private string _login = string.Empty;
    private int _playKey1;
    private int _playKey2;
    private int _loginKey1;
    private int _loginKey2;

    public override bool Read(ref PacketReader reader)
    {
        _login = reader.ReadStringZ().ToLowerInvariant();
        _playKey2 = reader.ReadInt32();
        _playKey1 = reader.ReadInt32();
        _loginKey1 = reader.ReadInt32();
        _loginKey2 = reader.ReadInt32();
        return true;
    }

    public override void Run()
    {
        // An empty name, or a client whose protocol was refused, is disconnected, as in the reference.
        if (_login.Length == 0 || !Owner.ProtocolOk)
        {
            Owner.Disconnect();
            return;
        }

        // A second login on a connection that already logs in is ignored, as the reference ignores it.
        if (Owner.Account is not null || Owner.State != GameClientState.Connected)
        {
            return;
        }

        var key = new GameSessionKey(_playKey1, _playKey2, _loginKey1, _loginKey2);
        if (Owner.Services.Authentication.Begin(_login, Owner, key) == GameAuthBegin.Started)
        {
            Owner.Account = _login;
            return;
        }

        // The account is already on this server, or the login half cannot be asked. The reference closes the connection in both cases.
        Owner.Disconnect();
    }
}
