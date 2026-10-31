// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/LoginController.java (banned_ip.cfg, addBanForAddress, isBannedAddress) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace L2.LoginServer.Security;

/// <summary>
/// The addresses that may not connect. The list is read from <c>banned_ip.cfg</c> at start-up, and the bans that a game server
/// requests are added to it in memory. The file lines are <c>IP [duration-in-milliseconds]</c>, as in the reference. An address
/// that is already banned is not extended.
/// </summary>
public sealed class BannedIpList
{
    private readonly ConcurrentDictionary<string, DateTimeOffset> _bans = new(StringComparer.Ordinal);
    private readonly TimeProvider _time;

    public BannedIpList(TimeProvider time) => _time = time;

    /// <summary>Reads the file, or starts with an empty list when it does not exist. A line without a duration is a permanent ban.</summary>
    public static BannedIpList Load(string path, TimeProvider time)
    {
        var list = new BannedIpList(time);
        if (!File.Exists(path))
        {
            return list;
        }

        foreach (var raw in File.ReadLines(path))
        {
            var line = raw.Trim();
            if (line.Length == 0 || line.StartsWith('#'))
            {
                continue;
            }

            var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
            var until = DateTimeOffset.MaxValue;
            if (parts.Length > 1 && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var milliseconds) && milliseconds > 0)
            {
                until = time.GetUtcNow().AddMilliseconds(milliseconds);
            }

            list._bans.TryAdd(parts[0], until);
        }

        return list;
    }

    /// <summary>Bans an address for a duration from now. An existing ban is kept as it is.</summary>
    public void BanFor(IPAddress address, TimeSpan duration) => BanUntil(address, _time.GetUtcNow() + duration);

    /// <summary>Bans an address until an absolute time. An existing ban is kept as it is.</summary>
    public void BanUntil(IPAddress address, DateTimeOffset until) => _bans.TryAdd(address.MapToIPv4().ToString(), until);

    /// <summary>
    /// Whether the address is banned. The exact address is checked and, for IPv4, the wildcard forms <c>a.b.c.0</c>,
    /// <c>a.b.0.0</c> and <c>a.0.0.0</c>, as the reference does. An expired entry is removed when it is found.
    /// </summary>
    public bool IsBanned(IPAddress address)
    {
        var now = _time.GetUtcNow();
        foreach (var key in Candidates(address))
        {
            if (!_bans.TryGetValue(key, out var until))
            {
                continue;
            }

            if (now < until)
            {
                return true;
            }

            _bans.TryRemove(new KeyValuePair<string, DateTimeOffset>(key, until));
        }

        return false;
    }

    private static IEnumerable<string> Candidates(IPAddress address)
    {
        var mapped = address.MapToIPv4();
        var text = mapped.ToString();
        yield return text;
        if (mapped.AddressFamily != AddressFamily.InterNetwork)
        {
            yield break;
        }

        var octets = text.Split('.');
        yield return $"{octets[0]}.{octets[1]}.{octets[2]}.0";
        yield return $"{octets[0]}.{octets[1]}.0.0";
        yield return $"{octets[0]}.0.0.0";
    }
}
