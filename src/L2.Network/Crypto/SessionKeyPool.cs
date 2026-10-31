// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/controller/LoginController.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Security.Cryptography;

namespace L2.Network.Crypto;

/// <summary>
/// The pool of login session keys. The server creates it once at start-up and hands one random key to each connection.
/// The reference uses twenty keys of sixteen bytes each.
/// </summary>
public sealed class SessionKeyPool
{
    public const int KeyCount = 20;
    public const int KeyLength = 16;

    private readonly byte[][] _keys = new byte[KeyCount][];

    public SessionKeyPool()
    {
        for (var i = 0; i < KeyCount; i++)
        {
            _keys[i] = new byte[KeyLength];
            RandomNumberGenerator.Fill(_keys[i]);
        }
    }

    /// <summary>Returns a copy of a randomly chosen key.</summary>
    public byte[] NextKey() => (byte[])_keys[RandomNumberGenerator.GetInt32(KeyCount)].Clone();
}
