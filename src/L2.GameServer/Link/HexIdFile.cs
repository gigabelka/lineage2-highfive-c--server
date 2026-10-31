#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/ServerConfig.java (loadHexid, saveHexid) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Security.Cryptography;
using L2.Commons.Ids;

namespace L2.GameServer.Link;

/// <summary>The identity of a game server: its hex id and, once the login half assigned one, its id.</summary>
/// <param name="HexId">The signed base-16 text of the hex id.</param>
/// <param name="ServerId">The id the login half assigned, or <c>null</c> when none is known yet.</param>
public sealed record HexIdentity(string HexId, int? ServerId);

/// <summary>
/// The <c>hexid.txt</c> file, in the reference's properties form: <c>HexID=</c> and <c>ServerID=</c>. The file is written only
/// when it does not exist, after the login half has accepted the registration.
/// </summary>
public static class HexIdFile
{
    /// <summary>Reads the file. Returns <c>null</c> when it does not exist or does not name a hex id.</summary>
    public static HexIdentity? Load(string path)
    {
        if (!File.Exists(path))
        {
            return null;
        }

        string? hexId = null;
        int? serverId = null;
        foreach (var raw in File.ReadLines(path))
        {
            var line = raw.Trim();
            var separator = line.IndexOf('=', StringComparison.Ordinal);
            if (line.StartsWith('#') || separator < 0)
            {
                continue;
            }

            var key = line[..separator].Trim();
            var value = line[(separator + 1)..].Trim();
            if (key == "HexID")
            {
                hexId = value;
            }
            else if (key == "ServerID" && int.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var parsed))
            {
                serverId = parsed;
            }
        }

        return hexId is null ? null : new HexIdentity(HexId.Normalize(hexId), serverId);
    }

    /// <summary>A new hex id: sixteen random, non-zero bytes, written as the signed text the file keeps.</summary>
    public static string Create()
    {
        var bytes = new byte[16];
        for (var index = 0; index < bytes.Length; index++)
        {
            bytes[index] = (byte)RandomNumberGenerator.GetInt32(1, 256);
        }

        return HexId.ToHex(bytes);
    }

    /// <summary>Writes the file, unless it already exists.</summary>
    public static void SaveIfMissing(string path, string hexId, int serverId)
    {
        if (File.Exists(path))
        {
            return;
        }

        File.WriteAllText(
            path,
            $"#the hexID to auth into login{Environment.NewLine}HexID={hexId}{Environment.NewLine}ServerID={serverId}{Environment.NewLine}");
    }
}
