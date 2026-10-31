namespace L2.Network.Crypto;

/// <summary>
/// The transformation applied to every packet of one connection. The two directions have independent state, and each
/// direction is used from one thread only: the read loop decrypts, the write loop encrypts.
/// </summary>
public interface IPacketCipher
{
    /// <summary>The number of bytes the payload occupies on the wire, including padding and trailer.</summary>
    /// <remarks>Call this before <see cref="Encrypt"/>: a cipher may change its state while it encrypts.</remarks>
    int EncryptedSize(int payloadLength);

    /// <summary>
    /// Encrypts in place. The buffer is <see cref="EncryptedSize"/> bytes long, the payload is in its first bytes and the
    /// rest is zero.
    /// </summary>
    void Encrypt(Span<byte> buffer);

    /// <summary>Decrypts in place. Returns <c>false</c> when the frame fails verification and the connection must close.</summary>
    bool Decrypt(Span<byte> buffer);
}
