#nullable enable
using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Clients;

/// <summary>
/// Logs a client packet the server ignores, once for each packet and reason. The log is the input of the opcode review at the end of the port:
/// every opcode the client sends is either implemented or listed as ignored. Ignoring a packet is never a reason to disconnect the client.
/// </summary>
public sealed class IgnoredPacketLog(ILogger<IgnoredPacketLog> logger)
{
    private readonly ConcurrentDictionary<(string Packet, string Reason), byte> _logged = new();

    /// <summary>Notes that a packet was ignored, and logs it the first time for this packet and reason.</summary>
    public void Record(string packet, string reason)
    {
        if (_logged.TryAdd((packet, reason), 0))
        {
            logger.LogInformation("Client packet {Packet} is ignored: {Reason}. It is logged once for each packet and reason.", packet, reason);
        }
    }
}
