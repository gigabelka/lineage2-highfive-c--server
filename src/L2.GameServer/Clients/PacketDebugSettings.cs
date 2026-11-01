#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/DevelopmentConfig.java (DebugClientPackets, DebugExClientPackets,
// DebugServerPackets, DebugUnknownPackets and ExcludedPacketList) and network/PacketLogger.java (the debug channel of the packets) (MIT, Copyright (c)
// 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Config;

namespace L2.GameServer.Clients;

/// <summary>
/// The packet-debug switches of <c>Development.ini</c>. A packet whose class name, without its <c>Packet</c> suffix, is in the excluded list is not
/// logged; the reference excludes the high-frequency packets such as <c>MoveToLocation</c> and <c>ValidatePosition</c> that way.
/// </summary>
/// <param name="DebugClientPackets">Whether the client packets are logged when they are parsed.</param>
/// <param name="DebugExClientPackets">Whether the extended (<c>0xD0</c>) client packets are logged.</param>
/// <param name="DebugServerPackets">Whether the server packets are logged when they are queued.</param>
/// <param name="DebugUnknownPackets">Whether a packet the dispatch table does not know is logged. The reference logs them by default.</param>
/// <param name="Excluded">The packet names that are never logged, such as <c>MoveToLocation</c>.</param>
public sealed record PacketDebugSettings(
    bool DebugClientPackets,
    bool DebugExClientPackets,
    bool DebugServerPackets,
    bool DebugUnknownPackets,
    IReadOnlySet<string> Excluded)
{
    /// <summary>Everything off, which is what the shipped file sets except the unknown packets.</summary>
    public static PacketDebugSettings Shipped { get; } = new(false, false, false, true, new HashSet<string>(StringComparer.OrdinalIgnoreCase));

    /// <summary>Reads the switches of <c>Development.ini</c>.</summary>
    public static PacketDebugSettings From(IniConfigReader ini)
    {
        var excluded = ini.GetString("ExcludedPacketList", string.Empty)
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        return new PacketDebugSettings(
            ini.GetBool("DebugClientPackets", false),
            ini.GetBool("DebugExClientPackets", false),
            ini.GetBool("DebugServerPackets", false),
            ini.GetBool("DebugUnknownPackets", true),
            excluded);
    }

    /// <summary>Whether a packet of that name is logged. <paramref name="name"/> is the class name or the label of an unknown opcode.</summary>
    public bool IsLogged(string name) => !Excluded.Contains(name);
}
