// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/crypt/NewCrypt.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Buffers.Binary;

namespace L2.Commons.Crypto;

/// <summary>
/// The packet transformations of the protocol: Blowfish in ECB mode, the XOR-of-dwords checksum and the XOR pass that
/// obfuscates the first packet of the login server. The Java name <c>crypt</c> is <see cref="Encrypt"/> here.
/// </summary>
public sealed class NewCrypt
{
    private const int ChecksumSize = 4;
    private const int XorKeyOffset = 4;
    private const int XorTrailerSize = 8;

    private readonly BlowfishEngine _engine;

    /// <exception cref="ArgumentException">The key is empty.</exception>
    public NewCrypt(ReadOnlySpan<byte> blowfishKey) => _engine = new BlowfishEngine(blowfishKey);

    /// <summary>Decrypts in place. The length must be a multiple of the block size.</summary>
    /// <exception cref="ArgumentException">The length is not a multiple of 8.</exception>
    public void Decrypt(Span<byte> data)
    {
        RequireBlocks(data);
        for (var i = 0; i < data.Length; i += BlowfishEngine.BlockSize)
        {
            _engine.DecryptBlock(data[i..]);
        }
    }

    /// <summary>Encrypts in place. The length must be a multiple of the block size.</summary>
    /// <exception cref="ArgumentException">The length is not a multiple of 8.</exception>
    public void Encrypt(Span<byte> data)
    {
        RequireBlocks(data);
        for (var i = 0; i < data.Length; i += BlowfishEngine.BlockSize)
        {
            _engine.EncryptBlock(data[i..]);
        }
    }

    /// <summary>
    /// Checks the checksum that the last four bytes carry: the XOR of all little-endian dwords of the data must be zero.
    /// Data shorter than one dword plus the checksum, or not a multiple of four bytes long, never verifies.
    /// </summary>
    public static bool VerifyChecksum(ReadOnlySpan<byte> data)
    {
        if ((data.Length & 3) != 0 || data.Length <= ChecksumSize)
        {
            return false;
        }

        var last = data.Length - ChecksumSize;
        uint checksum = 0;
        for (var position = 0; position < last; position += ChecksumSize)
        {
            checksum ^= BinaryPrimitives.ReadUInt32LittleEndian(data[position..]);
        }

        return BinaryPrimitives.ReadUInt32LittleEndian(data[last..]) == checksum;
    }

    /// <summary>Writes the checksum into the last four bytes, so that <see cref="VerifyChecksum"/> accepts the data.</summary>
    /// <exception cref="ArgumentException">The length is not a multiple of four, or is not longer than the checksum.</exception>
    public static void AppendChecksum(Span<byte> data)
    {
        if ((data.Length & 3) != 0 || data.Length <= ChecksumSize)
        {
            throw new ArgumentException("A checksum needs a length that is a multiple of four and longer than four bytes.", nameof(data));
        }

        var last = data.Length - ChecksumSize;
        uint checksum = 0;
        for (var position = 0; position < last; position += ChecksumSize)
        {
            checksum ^= BinaryPrimitives.ReadUInt32LittleEndian(data[position..]);
        }

        BinaryPrimitives.WriteUInt32LittleEndian(data[last..], checksum);
    }

    /// <summary>
    /// The XOR pass of the login server's first packet. Every dword from offset 4 up to the last eight bytes is added to a
    /// running key and XORed with it; the final key is written into the four bytes before the trailing block. The first
    /// dword and the trailing block are left unchanged.
    /// </summary>
    /// <exception cref="ArgumentException">The data is shorter than eight bytes.</exception>
    public static void EncXorPass(Span<byte> data, int xorKey)
    {
        if (data.Length < XorTrailerSize)
        {
            throw new ArgumentException("The XOR pass needs at least eight bytes.", nameof(data));
        }

        var end = data.Length - XorTrailerSize;
        var position = XorKeyOffset;
        var key = unchecked((uint)xorKey);
        while (position < end)
        {
            var block = BinaryPrimitives.ReadUInt32LittleEndian(data[position..]);
            key = unchecked(key + block);
            BinaryPrimitives.WriteUInt32LittleEndian(data[position..], block ^ key);
            position += 4;
        }

        BinaryPrimitives.WriteUInt32LittleEndian(data[position..], key);
    }

    private static void RequireBlocks(ReadOnlySpan<byte> data)
    {
        if (data.Length % BlowfishEngine.BlockSize != 0)
        {
            throw new ArgumentException("Blowfish works on whole 8-byte blocks.", nameof(data));
        }
    }
}
