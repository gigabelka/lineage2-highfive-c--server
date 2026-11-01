#nullable enable
using System.Collections.Concurrent;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Clients;

/// <summary>
/// Logs a client packet the server ignores, once for each packet and reason. The log is the input of the opcode review at the end of the port:
/// every opcode the client sends is either implemented or listed as ignored. Ignoring a packet is never a reason to disconnect the client.
/// </summary>
/// <remarks>
/// The reference's <c>DebugUnknownPackets</c> switch turns the unknown-packet log off; the port keeps the record either way, so the shutdown report
/// still lists what was ignored, and only skips the log line.
/// </remarks>
public sealed class IgnoredPacketLog(ILogger<IgnoredPacketLog> logger)
{
    private readonly ConcurrentDictionary<(string Packet, string Reason), byte> _logged = new();

    /// <summary>Notes that a packet was ignored, and logs it the first time for this packet and reason.</summary>
    /// <param name="log">Whether to write the line. The entry is recorded either way, so a report can list it.</param>
    public void Record(string packet, string reason, bool log = true)
    {
        if (!_logged.TryAdd((packet, reason), 0) || !log)
        {
            return;
        }

        logger.LogInformation("Client packet {Packet} is ignored: {Reason}. It is logged once for each packet and reason.", packet, reason);
    }

    /// <summary>Every packet and reason ignored so far, in a stable order. The shutdown report lists them.</summary>
    public IReadOnlyList<(string Packet, string Reason)> Snapshot() =>
        _logged.Keys.OrderBy(entry => entry.Packet, StringComparer.Ordinal).ThenBy(entry => entry.Reason, StringComparer.Ordinal).ToList();
}
