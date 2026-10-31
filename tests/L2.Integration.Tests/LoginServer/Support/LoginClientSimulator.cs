using System.Buffers.Binary;
using System.IO;
using System.Net;
using System.Net.Sockets;
using L2.Commons.Crypto;

namespace L2.Integration.Tests.LoginServer.Support;

/// <summary>
/// A login client as the wire sees it. The first packet is decrypted with the static phase, the later ones with the session key the
/// first packet carried, and the client's own packets are encrypted and checksummed the way the real client does it.
/// </summary>
internal sealed class LoginClientSimulator : IAsyncDisposable
{
    private static readonly byte[] StaticKey = [0x6b, 0x60, 0xcb, 0x5b, 0x82, 0xce, 0x90, 0xb1, 0xcc, 0x2b, 0x6c, 0x55, 0x6c, 0x6c, 0x6c, 0x6c];
    private readonly TcpClient _tcp;
    private NewCrypt? _session;

    private LoginClientSimulator(TcpClient tcp) => _tcp = tcp;

    public static async Task<LoginClientSimulator> ConnectAsync(IPEndPoint endPoint)
    {
        var tcp = new TcpClient { NoDelay = true };
        await tcp.ConnectAsync(endPoint.Address, endPoint.Port);
        return new LoginClientSimulator(tcp);
    }

    /// <summary>Reads and decodes the first packet, and takes the connection's session values from it.</summary>
    public async Task<InitInfo> ReadInitAsync()
    {
        var body = await ReadFrameBodyAsync();
        DecodeStaticPhase(body);

        var payload = body.AsSpan(0, 170);
        if (payload[0] != 0x00)
        {
            throw new InvalidDataException($"The first packet was opcode {payload[0]}, not Init.");
        }

        var sessionKey = payload.Slice(153, 16).ToArray();
        _session = new NewCrypt(sessionKey);
        return new InitInfo(
            BinaryPrimitives.ReadInt32LittleEndian(payload[1..]),
            ScrambledRsaKeyPair.Unscramble(payload.Slice(9, 128)));
    }

    /// <summary>Encrypts and sends one packet of the session. The packet is padded and checksummed as the client does.</summary>
    public async Task SendAsync(byte[] payload)
    {
        if (_session is null)
        {
            throw new InvalidOperationException("Read the init packet first.");
        }

        var length = payload.Length + 4;
        var body = new byte[length + ((8 - (length % 8)) % 8)];
        payload.CopyTo(body, 0);
        NewCrypt.AppendChecksum(body);
        _session.Encrypt(body);

        var frame = new byte[body.Length + 2];
        BinaryPrimitives.WriteUInt16LittleEndian(frame, (ushort)frame.Length);
        body.CopyTo(frame, 2);
        await _tcp.GetStream().WriteAsync(frame);
    }

    /// <summary>Reads one packet of the session. The returned payload starts with the opcode and may end with padding.</summary>
    public async Task<byte[]> ReceiveAsync()
    {
        if (_session is null)
        {
            throw new InvalidOperationException("Read the init packet first.");
        }

        var body = await ReadFrameBodyAsync();
        _session.Decrypt(body);
        if (!NewCrypt.VerifyChecksum(body))
        {
            throw new InvalidDataException("A session packet failed its checksum.");
        }

        return body;
    }

    /// <summary>Whether the server closes the connection without sending anything more.</summary>
    public async Task<bool> IsClosedAsync()
    {
        var buffer = new byte[1];
        var read = await _tcp.GetStream().ReadAsync(buffer).AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        return read == 0;
    }

    public ValueTask DisposeAsync()
    {
        _tcp.Dispose();
        return ValueTask.CompletedTask;
    }

    /// <summary>The first packet, decrypted with the static key and then with the XOR pass taken backwards.</summary>
    private static void DecodeStaticPhase(byte[] body)
    {
        new NewCrypt(StaticKey).Decrypt(body);

        // The server wrote the running key at the end. It undoes the pass from the last dword to the first: each plaintext dword is the
        // stored dword XORed with the key that follows it, and the key before it is the key minus the plaintext.
        var end = body.Length - 8;
        var key = BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(end));
        for (var position = end - 4; position >= 4; position -= 4)
        {
            var plain = BinaryPrimitives.ReadUInt32LittleEndian(body.AsSpan(position)) ^ key;
            BinaryPrimitives.WriteUInt32LittleEndian(body.AsSpan(position), plain);
            key -= plain;
        }
    }

    private async Task<byte[]> ReadFrameBodyAsync()
    {
        var stream = _tcp.GetStream();
        var header = new byte[2];
        await stream.ReadExactlyAsync(header.AsMemory()).AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        var body = new byte[BinaryPrimitives.ReadUInt16LittleEndian(header) - 2];
        await stream.ReadExactlyAsync(body.AsMemory()).AsTask().WaitAsync(TimeSpan.FromSeconds(10));
        return body;
    }
}

/// <summary>The values of the first packet that the client needs: the session id and the unscrambled modulus.</summary>
internal sealed record InitInfo(int SessionId, byte[] Modulus);
