// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/BlowFishKeygen.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Security.Cryptography;

namespace L2.Network.Crypto;

/// <summary>
/// Makes the 16-byte key of a game connection. The first eight bytes are random and the last eight are a fixed tail, which
/// the client expects. Only the random half is sent in the key packet.
/// </summary>
public static class GameKeyGenerator
{
    public const int KeyLength = 16;
    public const int RandomLength = 8;

    private static readonly byte[] Tail = [0xc8, 0x27, 0x93, 0x01, 0xa1, 0x6c, 0x31, 0x97];

    public static byte[] Create()
    {
        var key = new byte[KeyLength];
        RandomNumberGenerator.Fill(key.AsSpan(0, RandomLength));
        Tail.CopyTo(key, RandomLength);
        return key;
    }
}
