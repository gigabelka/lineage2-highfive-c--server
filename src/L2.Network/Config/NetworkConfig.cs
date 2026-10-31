// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/network/ConnectionConfig.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Threading;
using L2.Commons.Config;

namespace L2.Network.Config;

/// <summary>
/// Typed view of <c>Network.ini</c>. The read section is chosen by the caller: the login half and the game half differ in
/// <c>DropPackets</c>, <c>DropPacketThreshold</c> and <c>ThreadPoolSize</c>.
/// </summary>
/// <param name="PacketBacklog">
/// The number of packets one client may have waiting for execution. When it is full the read loop of that client stops, so
/// one slow client cannot make the server hold an unbounded queue. This key has no counterpart in the reference.
/// </param>
/// <param name="ListenBacklog">The pending-connection queue of the listening socket.</param>
public sealed record NetworkConfig(
    TimeSpan ShutdownWaitTime,
    ThreadPriority ThreadPriority,
    bool DropPackets,
    int DropPacketThreshold,
    int ThreadPoolSize,
    int PacketBacklog,
    int ListenBacklog)
{
    public static NetworkConfig From(IniConfigReader ini) => new(
        ShutdownWaitTime: TimeSpan.FromSeconds(ini.GetInt("ShutdownWaitTime", 5)),
        ThreadPriority: ToThreadPriority(ini.GetInt("ThreadPriority", 5)),
        DropPackets: ini.GetBool("DropPackets", false),
        DropPacketThreshold: ini.GetInt("DropPacketThreshold", 250),
        ThreadPoolSize: ini.GetInt("ThreadPoolSize", 2),
        PacketBacklog: Math.Max(1, ini.GetInt("PacketBacklog", 256)),
        ListenBacklog: Math.Max(1, ini.GetInt("ListenBacklog", 100)));

    /// <summary>The number of packet executor threads. A value below one means processor count x 4, as in the reference.</summary>
    public int ResolveThreadPoolSize(int processorCount) => ThreadPoolSize < 1 ? processorCount * 4 : ThreadPoolSize;

    /// <summary>Maps the reference's 1-10 scale onto the three-level priorities of .NET threads.</summary>
    private static ThreadPriority ToThreadPriority(int value) => Math.Clamp(value, 1, 10) switch
    {
        <= 2 => ThreadPriority.Lowest,
        <= 4 => ThreadPriority.BelowNormal,
        <= 6 => ThreadPriority.Normal,
        <= 8 => ThreadPriority.AboveNormal,
        _ => ThreadPriority.Highest,
    };
}
