// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/controller/LoginController.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Security.Cryptography;

namespace L2.Commons.Crypto;

/// <summary>
/// The RSA key pairs the login server hands out: one pair is picked at random for each client connection, and one for each
/// link handshake. The pool owns its pairs and disposes them.
/// </summary>
public sealed class RsaKeyPool : IDisposable
{
    /// <summary>The number of pairs the reference generates at start-up.</summary>
    public const int DefaultSize = 10;

    private readonly ScrambledRsaKeyPair[] _pairs;

    /// <exception cref="ArgumentOutOfRangeException">The size is below one.</exception>
    public RsaKeyPool(int size = DefaultSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(size, 1);
        _pairs = new ScrambledRsaKeyPair[size];
        for (var index = 0; index < size; index++)
        {
            _pairs[index] = ScrambledRsaKeyPair.Generate();
        }
    }

    /// <summary>The number of pairs in the pool.</summary>
    public int Size => _pairs.Length;

    /// <summary>Returns one pair chosen at random. The pair stays valid until the pool is disposed.</summary>
    public ScrambledRsaKeyPair Pick() => _pairs[RandomNumberGenerator.GetInt32(_pairs.Length)];

    public void Dispose()
    {
        foreach (var pair in _pairs)
        {
            pair.Dispose();
        }
    }
}
