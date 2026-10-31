// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/util/FloodProtectorListener.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Net;
using L2.LoginServer.Config;

namespace L2.LoginServer.Security;

/// <summary>
/// Limits how often one address may connect to the link listener. A connection is refused when it arrives too soon after the
/// previous one, during a burst, or while the address already holds the maximum number of connections. Without
/// <see cref="FloodSettings.Enabled"/> every connection is accepted and nothing is counted.
/// </summary>
public sealed class ConnectionThrottle(FloodSettings settings, TimeProvider time)
{
    private readonly object _gate = new();
    private readonly Dictionary<string, Entry> _entries = new(StringComparer.Ordinal);

    /// <summary>Decides whether a connection from <paramref name="address"/> is accepted. An accepted one must be released later.</summary>
    public bool TryAccept(IPAddress address)
    {
        if (!settings.Enabled)
        {
            return true;
        }

        var key = address.MapToIPv4().ToString();
        var now = time.GetUtcNow();
        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var entry))
            {
                entry = new Entry();
                _entries[key] = entry;
            }

            var gap = now - entry.Last;
            entry.Count++;
            entry.Last = now;

            var refused = (entry.Count > settings.FastConnectionLimit && gap < settings.NormalConnectionTime)
                || gap < settings.FastConnectionTime
                || entry.Count > settings.MaxConnectionPerIp;
            if (refused)
            {
                entry.Count--;
            }

            return !refused;
        }
    }

    /// <summary>Releases one connection that <see cref="TryAccept"/> accepted.</summary>
    public void Release(IPAddress address)
    {
        if (!settings.Enabled)
        {
            return;
        }

        var key = address.MapToIPv4().ToString();
        lock (_gate)
        {
            if (!_entries.TryGetValue(key, out var entry))
            {
                return;
            }

            entry.Count--;
            if (entry.Count <= 0)
            {
                _entries.Remove(key);
            }
        }
    }

    private sealed class Entry
    {
        public int Count { get; set; }

        public DateTimeOffset Last { get; set; }
    }
}
