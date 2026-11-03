#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/serverpackets/{SkillCoolTime,ExUISetting}.java and
// network/clientpackets/RequestSkillCoolTime.java (MIT, Copyright (c) 2013 L2jMobius). Reimplemented from the behaviour of
// network/clientpackets/{RequestManorList,RequestKeyMapping,RequestAllFortressInfo,RequestSaveInventoryOrder}.java and
// network/serverpackets/{ExSendManorList,ExShowFortressInfo}.java (GPL; see docs/licensing-rewrite.md).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>The client asks for the castles of the manor window. The packet has no body.</summary>
internal sealed class RequestManorListPacket : ReadablePacket<GameClient>
{
    public override bool Read(ref PacketReader reader) => true;

    public override void Run() => Owner.SendManorList();
}

/// <summary>The client asks for the key bindings it stored on the server. The packet has no body.</summary>
internal sealed class RequestKeyMappingPacket : ReadablePacket<GameClient>
{
    public override bool Read(ref PacketReader reader) => true;

    public override void Run() => Owner.SendUiSettings();
}

/// <summary>The client asks for the cooldowns of its skills. The packet has no body.</summary>
internal sealed class RequestSkillCoolTimePacket : ReadablePacket<GameClient>
{
    public override bool Read(ref PacketReader reader) => true;

    public override void Run() => Owner.SendSkillCoolTime();
}

/// <summary>The client asks for the fortresses of the siege window. The packet has no body.</summary>
internal sealed class RequestAllFortressInfoPacket : ReadablePacket<GameClient>
{
    public override bool Read(ref PacketReader reader) => true;

    public override void Run() => Owner.SendFortressInfo();
}

/// <summary>
/// The client reports the order of its bag: the object id of each item, with the place the player put it in. The count is held at the client's own
/// limit, so a longer list is read only as far as the limit.
/// </summary>
internal sealed class RequestSaveInventoryOrderPacket : ReadablePacket<GameClient>
{
    /// <summary>The most entries the client's bag has.</summary>
    internal const int Limit = 125;

    private readonly List<(int ObjectId, int Order)> _order = [];

    public override bool Read(ref PacketReader reader)
    {
        if (reader.Remaining < sizeof(int))
        {
            return false;
        }

        var count = Math.Min(reader.ReadInt32(), Limit);
        for (var index = 0; index < count; index++)
        {
            if (reader.Remaining < 2 * sizeof(int))
            {
                return false;
            }

            _order.Add((reader.ReadInt32(), reader.ReadInt32()));
        }

        return true;
    }

    public override void Run() => Owner.SaveInventoryOrder(_order);
}

/// <summary>
/// The castles of the manor window: how many there are, then the id and the lower-cased name of each, in the order of the ids. The port has no castles,
/// so the nine of the map are listed with their names, which is all the window needs to open.
/// </summary>
internal sealed class ExSendManorListPacket : ViewPacket
{
    private static readonly string[] CastleNames = ["gludio", "dion", "giran", "oren", "aden", "innadril", "goddard", "rune", "schuttgart"];

    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Extended);
        writer.WriteInt16((short)ExtendedGameServerOpcodes.ExSendManorList);
        writer.WriteInt32(CastleNames.Length);
        for (var index = 0; index < CastleNames.Length; index++)
        {
            writer.WriteInt32(index + 1);
            writer.WriteStringZ(CastleNames[index]);
        }
    }
}

/// <summary>The key bindings the server stored for the character. The port stores none, so the length is zero and the client keeps its own.</summary>
internal sealed class ExUiSettingPacket : ViewPacket
{
    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Extended);
        writer.WriteInt16((short)ExtendedGameServerOpcodes.ExUiSetting);
        writer.WriteInt32(0);
    }
}

/// <summary>The fortresses of the siege window. The port has no fortresses, so the list is empty.</summary>
internal sealed class ExShowFortressInfoPacket : ViewPacket
{
    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.Extended);
        writer.WriteInt16((short)ExtendedGameServerOpcodes.ExShowFortressInfo);
        writer.WriteInt32(0);
    }
}

/// <summary>
/// The skills that are still in their reuse delay: the id, the level, the whole delay and the time left, the last two in seconds. The delay of a skill
/// that was started with none is shown as the time left, and the time left is never shown as less than a second, as the reference writes them.
/// </summary>
internal sealed class SkillCoolTimePacket(IReadOnlyList<(Creature.SkillReuse Reuse, int RemainingMilliseconds)> reuses) : ViewPacket
{
    protected override void WriteView(PacketWriter writer)
    {
        writer.WriteByte(GameServerOpcodes.SkillCoolTime);
        writer.WriteInt32(reuses.Count);
        foreach (var (reuse, remaining) in reuses)
        {
            writer.WriteInt32(reuse.SkillId);
            writer.WriteInt32(reuse.SkillLevel);
            writer.WriteInt32((reuse.TotalMilliseconds > 0 ? reuse.TotalMilliseconds : remaining) / 1000);
            writer.WriteInt32(Math.Max(1, remaining / 1000));
        }
    }
}
