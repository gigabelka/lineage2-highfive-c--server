// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/crypt/BlowfishEngine.java (MIT, Copyright (c) 2013 L2jMobius).
// The Java file is itself derived from the Blowfish engine of the BouncyCastle JCE (MIT, Copyright (c) 2000 The Legion of the Bouncy Castle).
// See NOTICE in the repository root.
using System.Buffers.Binary;

namespace L2.Commons.Crypto;

/// <summary>
/// Blowfish in ECB mode, with the word order of the Lineage II protocol. The key schedule is the standard one. Each
/// 8-byte block is split into two 32-bit halves that are read and written little-endian, which a standard Blowfish
/// implementation does not do, so its output cannot be used as is. The key may be any length from 1 byte to 56 bytes;
/// the protocol uses 16, 22 and 40.
/// </summary>
public sealed class BlowfishEngine
{
    public const int BlockSize = 8;

    private const int Rounds = 16;
    private const int SboxSize = 256;
    private const int PSize = Rounds + 2;

    private readonly uint[] _p = new uint[PSize];
    private readonly uint[] _s0 = new uint[SboxSize];
    private readonly uint[] _s1 = new uint[SboxSize];
    private readonly uint[] _s2 = new uint[SboxSize];
    private readonly uint[] _s3 = new uint[SboxSize];

    /// <exception cref="ArgumentException">The key is empty.</exception>
    public BlowfishEngine(ReadOnlySpan<byte> key)
    {
        if (key.IsEmpty)
        {
            throw new ArgumentException("A Blowfish key must not be empty.", nameof(key));
        }

        BlowfishTables.InitialP.CopyTo(_p, 0);
        BlowfishTables.InitialS0.CopyTo(_s0, 0);
        BlowfishTables.InitialS1.CopyTo(_s1, 0);
        BlowfishTables.InitialS2.CopyTo(_s2, 0);
        BlowfishTables.InitialS3.CopyTo(_s3, 0);

        // XOR the P-array with the key, cycling through the key bytes, most significant byte first.
        var keyIndex = 0;
        for (var i = 0; i < PSize; i++)
        {
            uint data = 0;
            for (var j = 0; j < 4; j++)
            {
                data = (data << 8) | key[keyIndex++];
                if (keyIndex >= key.Length)
                {
                    keyIndex = 0;
                }
            }

            _p[i] ^= data;
        }

        // Replace the P-array and the four S-boxes with the output of the cipher itself, in order.
        ProcessTable(0, 0, _p);
        ProcessTable(_p[PSize - 2], _p[PSize - 1], _s0);
        ProcessTable(_s0[SboxSize - 2], _s0[SboxSize - 1], _s1);
        ProcessTable(_s1[SboxSize - 2], _s1[SboxSize - 1], _s2);
        ProcessTable(_s2[SboxSize - 2], _s2[SboxSize - 1], _s3);
    }

    /// <summary>Encrypts one 8-byte block in place.</summary>
    /// <exception cref="ArgumentException">The span is shorter than one block.</exception>
    public void EncryptBlock(Span<byte> block)
    {
        var xl = BinaryPrimitives.ReadUInt32LittleEndian(block);
        var xr = BinaryPrimitives.ReadUInt32LittleEndian(block[4..]);
        EncryptHalves(ref xl, ref xr);
        WriteBlock(block, xr, xl);
    }

    /// <summary>Decrypts one 8-byte block in place.</summary>
    /// <exception cref="ArgumentException">The span is shorter than one block.</exception>
    public void DecryptBlock(Span<byte> block)
    {
        var xl = BinaryPrimitives.ReadUInt32LittleEndian(block);
        var xr = BinaryPrimitives.ReadUInt32LittleEndian(block[4..]);
        xl ^= _p[17];
        for (var i = 16; i >= 2; i -= 2)
        {
            xr ^= F(xl) ^ _p[i];
            xl ^= F(xr) ^ _p[i - 1];
        }

        xr ^= _p[0];
        WriteBlock(block, xr, xl);
    }

    private static void WriteBlock(Span<byte> block, uint xr, uint xl)
    {
        BinaryPrimitives.WriteUInt32LittleEndian(block, xr);
        BinaryPrimitives.WriteUInt32LittleEndian(block[4..], xl);
    }

    /// <summary>The Feistel round function over the four S-boxes.</summary>
    private uint F(uint x) => ((_s0[x >> 24] + _s1[(x >> 16) & 0xff]) ^ _s2[(x >> 8) & 0xff]) + _s3[x & 0xff];

    /// <summary>Runs the 16 rounds on a pair of halves; the result is left in <paramref name="xl"/> and <paramref name="xr"/>.</summary>
    private void EncryptHalves(ref uint xl, ref uint xr)
    {
        xl ^= _p[0];
        for (var i = 1; i <= 15; i += 2)
        {
            xr ^= F(xl) ^ _p[i];
            xl ^= F(xr) ^ _p[i + 1];
        }

        xr ^= _p[17];
    }

    /// <summary>Encrypts consecutive pairs of words and stores the result, used only by the key schedule.</summary>
    private void ProcessTable(uint xl, uint xr, uint[] table)
    {
        for (var s = 0; s < table.Length; s += 2)
        {
            EncryptHalves(ref xl, ref xr);
            table[s] = xr;
            table[s + 1] = xl;

            // The next pair starts from the stored words, in the swapped order the reference uses.
            (xl, xr) = (xr, xl);
        }
    }
}
