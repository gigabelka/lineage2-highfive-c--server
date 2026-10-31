// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/data/GameServerTable.java and java/org/l2jmobius/gameserver/LoginServerThread.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Numerics;

namespace L2.Commons.Ids;

/// <summary>
/// The hexadecimal identity of a game server. The reference keeps it as a signed integer in base 16, for example
/// <c>-2ad66b3f483c22be097019f55c8abdf0</c>, in <c>hexid.txt</c> and in the <c>gameservers</c> table. On the link it sends the
/// minimal two's-complement bytes of that integer, which is <see cref="BigInteger.ToByteArray()"/> in the reference.
/// </summary>
public static class HexId
{
    /// <summary>Converts the signed base-16 text to the minimal two's-complement bytes, big-endian.</summary>
    /// <exception cref="FormatException">The text is not a signed hexadecimal number.</exception>
    public static byte[] FromHex(string hex)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(hex);
        var negative = hex.StartsWith('-');
        var digits = negative ? hex[1..] : hex;

        // A leading zero keeps the parse unsigned: AllowHexSpecifier reads a set high bit as a negative value.
        var magnitude = BigInteger.Parse("0" + digits, NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture);
        return (negative ? -magnitude : magnitude).ToByteArray(isUnsigned: false, isBigEndian: true);
    }

    /// <summary>Converts minimal two's-complement big-endian bytes to the signed base-16 text, lower case, without leading zeros.</summary>
    public static string ToHex(ReadOnlySpan<byte> bytes)
    {
        var value = new BigInteger(bytes, isUnsigned: false, isBigEndian: true);
        var digits = BigInteger.Abs(value).ToString("x", CultureInfo.InvariantCulture).TrimStart('0');
        return (value.Sign < 0 ? "-" : string.Empty) + (digits.Length == 0 ? "0" : digits);
    }

    /// <summary>Returns the canonical text of the given hex form, so that two spellings of one identity compare equal.</summary>
    public static string Normalize(string hex) => ToHex(FromHex(hex));
}
