// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/data/GameServerTable.java (the subnet and host selection) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Buffers.Binary;
using System.Globalization;
using System.Net;
using System.Net.Sockets;

namespace L2.LoginServer.GameServers;

/// <summary>An IPv4 subnet in CIDR form, such as <c>192.168.0.0/16</c>. It matches IPv4-mapped IPv6 addresses too.</summary>
public readonly record struct Subnet(uint Network, uint Mask)
{
    /// <summary>Parses <c>a.b.c.d/n</c>. Without a prefix the subnet is a single address.</summary>
    /// <exception cref="FormatException">The text is not a valid subnet.</exception>
    public static Subnet Parse(string text)
    {
        var parts = text.Split('/');
        if (parts.Length > 2 || !IPAddress.TryParse(parts[0], out var address) || address.AddressFamily != AddressFamily.InterNetwork)
        {
            throw new FormatException($"'{text}' is not an IPv4 subnet.");
        }

        var prefix = parts.Length == 2
            ? int.Parse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture)
            : 32;
        if (prefix is < 0 or > 32)
        {
            throw new FormatException($"'{text}' has a prefix outside 0-32.");
        }

        var mask = prefix == 0 ? 0u : uint.MaxValue << (32 - prefix);
        return new Subnet(ToUInt32(address) & mask, mask);
    }

    /// <summary>Whether the address lies inside the subnet.</summary>
    public bool Contains(IPAddress address)
    {
        var mapped = address.MapToIPv4();
        return mapped.AddressFamily == AddressFamily.InterNetwork && (ToUInt32(mapped) & Mask) == Network;
    }

    private static uint ToUInt32(IPAddress address) => BinaryPrimitives.ReadUInt32BigEndian(address.GetAddressBytes());
}

/// <summary>One line of a game server's address table: the address it is reachable on for clients in <see cref="Subnet"/>.</summary>
public readonly record struct HostEntry(Subnet Subnet, string Address);
