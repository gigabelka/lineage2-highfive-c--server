// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/controller/ScrambledKeyPair.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Numerics;
using System.Security.Cryptography;

namespace L2.Commons.Crypto;

/// <summary>
/// An RSA-1024 key pair whose public modulus is sent to the client in scrambled form. The scrambling is the four-step
/// byte permutation of the reference; the client undoes it before it encrypts with the modulus. Decryption is the raw
/// RSA operation with no padding, which is what the client produces.
/// </summary>
public sealed class ScrambledRsaKeyPair : IDisposable
{
    public const int ModulusLength = 128;

    private readonly BigInteger _modulus;
    private readonly BigInteger _privateExponent;
    private readonly byte[] _modulusBytes;
    private readonly byte[] _scrambledModulus;
    private readonly RSA _rsa;

    private ScrambledRsaKeyPair(RSA rsa)
    {
        _rsa = rsa;
        var parameters = rsa.ExportParameters(includePrivateParameters: true);
        _modulus = ToBigInteger(parameters.Modulus!);
        _privateExponent = ToBigInteger(parameters.D!);
        _modulusBytes = FixedLength(parameters.Modulus!);
        _scrambledModulus = Scramble(_modulusBytes);
    }

    /// <summary>Generates a new 1024-bit key pair with the public exponent 65537.</summary>
    public static ScrambledRsaKeyPair Generate() => new(RSA.Create(1024));

    /// <summary>The 128-byte modulus in its scrambled form, as sent in the login server's first packet.</summary>
    public byte[] ScrambledModulus => _scrambledModulus;

    /// <summary>
    /// The 128-byte modulus as it is, without scrambling. The inter-server link sends this form, so the game half can encrypt
    /// its key with it.
    /// </summary>
    public byte[] Modulus => (byte[])_modulusBytes.Clone();

    /// <summary>
    /// Raw RSA decryption of one 128-byte block, with no padding. The result is left-padded to 128 bytes, which is the
    /// JCE <c>RSA/ECB/NoPadding</c> behaviour.
    /// </summary>
    /// <exception cref="ArgumentException">The block is not 128 bytes, or it is not smaller than the modulus.</exception>
    public byte[] DecryptNoPadding(ReadOnlySpan<byte> block)
    {
        if (block.Length != ModulusLength)
        {
            throw new ArgumentException($"The block must be {ModulusLength} bytes long.", nameof(block));
        }

        var cipher = ToBigInteger(block);
        if (cipher >= _modulus)
        {
            throw new ArgumentException("The block is not smaller than the modulus.", nameof(block));
        }

        return FixedLength(BigInteger.ModPow(cipher, _privateExponent, _modulus));
    }

    /// <summary>
    /// Scrambles a 128-byte modulus with the four steps of the reference. A modulus with a leading zero byte, as produced by
    /// <see cref="BigInteger.ToByteArray()"/>, must be stripped to 128 bytes before it is passed in.
    /// </summary>
    public static byte[] Scramble(ReadOnlySpan<byte> modulus)
    {
        if (modulus.Length != ModulusLength)
        {
            throw new ArgumentException($"The modulus must be {ModulusLength} bytes long.", nameof(modulus));
        }

        var scrambled = modulus.ToArray();

        // Step 1: swap bytes 0x00-0x03 with 0x4d-0x50.
        for (var i = 0; i < 4; i++)
        {
            (scrambled[i], scrambled[0x4d + i]) = (scrambled[0x4d + i], scrambled[i]);
        }

        // Step 2: XOR the first 0x40 bytes with the last 0x40 bytes.
        for (var i = 0; i < 0x40; i++)
        {
            scrambled[i] ^= scrambled[0x40 + i];
        }

        // Step 3: XOR bytes 0x0d-0x10 with bytes 0x34-0x37.
        for (var i = 0; i < 4; i++)
        {
            scrambled[0x0d + i] ^= scrambled[0x34 + i];
        }

        // Step 4: XOR the last 0x40 bytes with the first 0x40 bytes.
        for (var i = 0; i < 0x40; i++)
        {
            scrambled[0x40 + i] ^= scrambled[i];
        }

        return scrambled;
    }

    /// <summary>The inverse of <see cref="Scramble"/>: the steps run in reverse order, which is how the client restores the modulus.</summary>
    public static byte[] Unscramble(ReadOnlySpan<byte> scrambled)
    {
        if (scrambled.Length != ModulusLength)
        {
            throw new ArgumentException($"The modulus must be {ModulusLength} bytes long.", nameof(scrambled));
        }

        var modulus = scrambled.ToArray();

        for (var i = 0; i < 0x40; i++)
        {
            modulus[0x40 + i] ^= modulus[i];
        }

        for (var i = 0; i < 4; i++)
        {
            modulus[0x0d + i] ^= modulus[0x34 + i];
        }

        for (var i = 0; i < 0x40; i++)
        {
            modulus[i] ^= modulus[0x40 + i];
        }

        for (var i = 0; i < 4; i++)
        {
            (modulus[i], modulus[0x4d + i]) = (modulus[0x4d + i], modulus[i]);
        }

        return modulus;
    }

    public void Dispose() => _rsa.Dispose();

    private static BigInteger ToBigInteger(ReadOnlySpan<byte> bigEndian) =>
        new(bigEndian, isUnsigned: true, isBigEndian: true);

    private static byte[] FixedLength(ReadOnlySpan<byte> bigEndian)
    {
        // Strips the leading zero that an RSA export may carry, then pads the value back to the modulus length.
        var trimmed = bigEndian.TrimStart((byte)0);
        var result = new byte[ModulusLength];
        trimmed.CopyTo(result.AsSpan(ModulusLength - trimmed.Length));
        return result;
    }

    private static byte[] FixedLength(BigInteger value) => FixedLength(value.ToByteArray(isUnsigned: true, isBigEndian: true));
}
