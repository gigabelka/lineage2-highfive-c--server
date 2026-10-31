// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/loginserverpackets/send/BlowFishKey.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Numerics;

namespace L2.Commons.Crypto;

/// <summary>
/// Raw RSA encryption with no padding, the counterpart of <see cref="ScrambledRsaKeyPair.DecryptNoPadding"/>. The game half
/// uses it to send its link key to the login half. The public exponent is 65537, as in the reference.
/// </summary>
public static class RawRsa
{
    private const int PublicExponent = 65537;

    /// <summary>
    /// Encrypts <paramref name="data"/> read as one big-endian integer and returns the result left-padded to the length of
    /// the modulus, which is the <c>RSA/ECB/NoPadding</c> behaviour of the reference.
    /// </summary>
    /// <param name="modulus">The big-endian modulus. A leading zero byte, as produced by <see cref="BigInteger.ToByteArray()"/>, is allowed.</param>
    /// <param name="data">The plaintext. It must be smaller than the modulus.</param>
    /// <exception cref="ArgumentException">The data is not smaller than the modulus.</exception>
    public static byte[] EncryptNoPadding(ReadOnlySpan<byte> modulus, ReadOnlySpan<byte> data)
    {
        var n = new BigInteger(modulus, isUnsigned: true, isBigEndian: true);
        var m = new BigInteger(data, isUnsigned: true, isBigEndian: true);
        if (m >= n)
        {
            throw new ArgumentException("The data is not smaller than the modulus.", nameof(data));
        }

        var cipher = BigInteger.ModPow(m, PublicExponent, n).ToByteArray(isUnsigned: true, isBigEndian: true);
        var length = (int)((n.GetBitLength() + 7) / 8);
        var result = new byte[length];
        cipher.CopyTo(result.AsSpan(length - cipher.Length));
        return result;
    }
}
