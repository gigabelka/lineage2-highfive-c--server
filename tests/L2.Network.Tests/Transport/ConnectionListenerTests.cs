using FluentAssertions;
using L2.Network.Crypto;
using L2.Network.Packets;
using L2.Network.Tests.Support;
using Xunit;

namespace L2.Network.Tests.Transport;

/// <remarks>
/// These tests run real loopback sockets. The protocol is the test protocol in <c>Support/TestProtocol.cs</c>: opcode 1 echoes
/// an int, opcode 2 blocks until the gate opens, opcode 7 switches the game cipher on.
/// </remarks>
public sealed class ConnectionListenerTests
{
    private const int XorKeyValue = 0x12345678;

    [Fact]
    public async Task Frame_sent_one_byte_at_a_time_is_decoded_once()
    {
        await using var server = TestServer.Start();
        await using var peer = await server.ConnectPeerAsync();

        foreach (var value in Peer.Frame(0x01, 0x2a, 0, 0, 0))
        {
            await peer.SendAsync(new[] { value });
        }

        await Wait.UntilAsync(() => server.Recorder.Count == 1);
        server.Recorder.Values.Should().Equal(42);
    }

    [Fact]
    public async Task Keep_alive_headers_are_skipped_and_the_connection_stays_open()
    {
        await using var server = TestServer.Start();
        await using var peer = await server.ConnectPeerAsync();

        var bytes = new List<byte>();
        bytes.AddRange([0x00, 0x00]);
        bytes.AddRange([0x02, 0x00]);
        bytes.AddRange(Peer.Frame(0x01, 7, 0, 0, 0));
        bytes.AddRange([0x01, 0x00]);
        bytes.AddRange(Peer.Frame(0x01, 8, 0, 0, 0));
        await peer.SendAsync(bytes.ToArray());

        await Wait.UntilAsync(() => server.Recorder.Count == 2);
        server.Recorder.Values.Should().Equal(7, 8);
        (await ClientOf(server)).IsConnected.Should().BeTrue();
    }

    [Fact]
    public async Task Packets_of_one_client_run_in_the_order_they_arrived()
    {
        await using var server = TestServer.Start();
        await using var peer = await server.ConnectPeerAsync();

        var bytes = new List<byte>();
        for (var value = 0; value < 1000; value++)
        {
            bytes.AddRange(Peer.Frame(0x01, (byte)value, (byte)(value >> 8), 0, 0));
        }

        await peer.SendAsync(bytes.ToArray());

        await Wait.UntilAsync(() => server.Recorder.Count == 1000);
        server.Recorder.Values.Should().Equal(Enumerable.Range(0, 1000));
    }

    [Fact]
    public async Task Packets_of_different_clients_run_in_parallel()
    {
        await using var server = TestServer.Start(threads: 2);
        await using var blocked = await server.ConnectPeerAsync();
        await using var other = await server.ConnectPeerAsync();

        await blocked.SendAsync(Peer.Frame(0x02, 0, 0, 0, 0));
        await other.SendAsync(Peer.Frame(0x01, 99, 0, 0, 0));

        await Wait.UntilAsync(() => server.Recorder.Contains(99));
        server.Recorder.Gate.Task.IsCompleted.Should().BeFalse("the first client is still blocked while the second one runs");
        server.Recorder.OpenGate();
    }

    [Fact]
    public async Task A_full_mailbox_stops_the_read_loop_and_no_packet_is_lost()
    {
        await using var server = TestServer.Start(TestServer.DefaultConfig() with { PacketBacklog = 2 });
        await using var peer = await server.ConnectPeerAsync();

        var bytes = new List<byte>(Peer.Frame(0x02, 0, 0, 0, 0));
        for (var value = 0; value < 20; value++)
        {
            bytes.AddRange(Peer.Frame(0x01, (byte)value, 0, 0, 0));
        }

        await peer.SendAsync(bytes.ToArray());
        await Task.Delay(200);
        server.Recorder.Count.Should().Be(0, "the first packet holds the client's thread until the gate opens");

        server.Recorder.OpenGate();
        await Wait.UntilAsync(() => server.Recorder.Count == 20);
        server.Recorder.Values.Should().Equal(Enumerable.Range(0, 20));
    }

    [Fact]
    public async Task Disconnect_runs_the_disconnect_hook_once_however_often_it_is_called()
    {
        await using var server = TestServer.Start();
        await using var peer = await server.ConnectPeerAsync();
        var client = await ClientOf(server);

        await Task.WhenAll(Enumerable.Range(0, 5).Select(_ => Task.Run(client.Disconnect)));

        client.DisconnectHookRuns.Should().Be(1);
        client.IsConnected.Should().BeFalse();
        (await peer.WaitForCloseAsync(TimeSpan.FromSeconds(5))).Should().BeTrue("the peer sees the connection close");
    }

    [Fact]
    public async Task Stopping_the_listener_disconnects_every_client()
    {
        await using var server = TestServer.Start();
        await using var first = await server.ConnectPeerAsync();
        await using var second = await server.ConnectPeerAsync();
        await using var third = await server.ConnectPeerAsync();
        await Wait.UntilAsync(() => server.Clients.Count == 3);

        await server.Listener.StopAsync();

        server.Clients.Should().OnlyContain(client => client.Closed.IsCompleted);
        server.Listener.ConnectionCount.Should().Be(0);
        (await first.WaitForCloseAsync(TimeSpan.FromSeconds(5))).Should().BeTrue();
        (await second.WaitForCloseAsync(TimeSpan.FromSeconds(5))).Should().BeTrue();
        (await third.WaitForCloseAsync(TimeSpan.FromSeconds(5))).Should().BeTrue();
    }

    [Fact]
    public async Task Close_sends_the_last_packet_then_closes_and_ignores_later_writes()
    {
        await using var server = TestServer.Start();
        await using var peer = await server.ConnectPeerAsync();
        var client = await ClientOf(server);

        client.Close(new RawPacket([0xee]));
        client.WritePacket(new RawPacket([0xff]));

        (await peer.ReadFrameAsync())!.Should().Equal(0xee);
        (await peer.ReadFrameAsync()).Should().BeNull("nothing follows the last packet, and the connection then closes");
    }

    [Fact]
    public async Task Packets_marked_droppable_are_discarded_under_pressure_and_others_are_kept()
    {
        var config = TestServer.DefaultConfig() with { DropPackets = true, DropPacketThreshold = 0 };
        await using var server = TestServer.Start(config);
        await using var peer = await server.ConnectPeerAsync();
        var client = await ClientOf(server);

        // The peer does not read yet, so the write loop blocks on the first large packet and the rest queue up.
        var large = new byte[60000];
        for (var i = 0; i < 1000; i++)
        {
            client.WritePacket(new RawPacket(large));
        }

        for (var i = 0; i < 50; i++)
        {
            client.WritePacket(new RawPacket([0xd0], droppable: true));
        }

        client.WritePacket(new RawPacket([0xaa]));

        var frames = new List<byte[]>();
        while (await peer.ReadFrameAsync() is { } frame)
        {
            frames.Add(frame);
            if (frame.Length == 1)
            {
                break;
            }
        }

        frames.Should().HaveCount(1001, "every large packet and the final small one arrive");
        frames.Count(frame => frame.Length == 1 && frame[0] == 0xd0).Should().Be(0, "droppable packets were discarded");
        frames[^1].Should().Equal(0xaa);
    }

    [Fact]
    public async Task Packet_longer_than_a_frame_is_not_sent_and_the_connection_survives()
    {
        await using var server = TestServer.Start();
        await using var peer = await server.ConnectPeerAsync();
        var client = await ClientOf(server);

        client.WritePacket(new RawPacket(new byte[70000]));
        client.WritePacket(new RawPacket([0xab]));

        (await peer.ReadFrameAsync())!.Should().Equal(0xab);
        client.IsConnected.Should().BeTrue();
    }

    [Fact]
    public async Task Login_cipher_wraps_the_first_packet_and_the_client_can_decode_it()
    {
        var init = Enumerable.Range(0, 170).Select(value => (byte)(value * 7)).ToArray();
        await using var server = TestServer.Start(configure: client =>
        {
            client.Cipher = new LoginCipher(ClientSide.SessionKey(), () => XorKeyValue);
            client.Connected = self => self.WritePacket(new RawPacket(init));
        });
        await using var peer = await server.ConnectPeerAsync();

        var wire = await peer.ReadFrameAsync();

        wire.Should().NotBeNull();
        wire!.Should().HaveCount(192);
        ClientSide.DecodeStaticPhase(wire, XorKeyValue).AsSpan(0, 170).ToArray().Should().Equal(init);
    }

    [Fact]
    public async Task Login_session_packet_is_decrypted_before_its_opcode_is_read()
    {
        var init = new byte[170];
        await using var server = TestServer.Start(configure: client =>
        {
            client.Cipher = new LoginCipher(ClientSide.SessionKey(), () => XorKeyValue);
            client.Connected = self => self.WritePacket(new RawPacket(init));
        });
        await using var peer = await server.ConnectPeerAsync();
        await peer.ReadFrameAsync();

        var payload = new byte[] { 0x01, 42, 0, 0, 0 };
        await peer.SendAsync(Peer.Frame(ClientSide.SessionFrame(payload, 24)));

        await Wait.UntilAsync(() => server.Recorder.Count == 1);
        server.Recorder.Values.Should().Equal(42);
    }

    [Fact]
    public async Task Login_frame_that_fails_its_checksum_closes_the_connection()
    {
        await using var server = TestServer.Start(configure: client =>
        {
            client.Cipher = new LoginCipher(ClientSide.SessionKey(), () => XorKeyValue);
        });
        await using var peer = await server.ConnectPeerAsync();
        var damaged = ClientSide.SessionFrame([0x01, 42, 0, 0, 0], 24);
        damaged[3] ^= 0x40;

        await peer.SendAsync(Peer.Frame(damaged));

        (await peer.WaitForCloseAsync(TimeSpan.FromSeconds(5))).Should().BeTrue("a frame that fails verification ends the connection");
        server.Recorder.Count.Should().Be(0);
    }

    [Fact]
    public async Task Game_cipher_is_switched_on_by_the_client_s_first_packet_and_both_directions_agree()
    {
        var gameKey = Enumerable.Range(0, 16).Select(value => (byte)(value * 11 + 1)).ToArray();
        await using var server = TestServer.Start(configure: client => client.GameKey = gameKey);
        await using var peer = await server.ConnectPeerAsync();

        // The client's first packet goes out in clear. Passing it through the cipher once switches the client side on, the same way
        // the server's first encrypt does, so the counter in the key starts from the same place on both ends.
        var clientCipher = new GameCipher(gameKey);
        var protocolVersion = new byte[] { 0x07 };
        clientCipher.Encrypt(protocolVersion);
        await peer.SendAsync(Peer.Frame(protocolVersion));

        var keyPacket = await peer.ReadFrameAsync();
        keyPacket.Should().Equal(new byte[] { 0x2e, 0x01, 0x02, 0x03, 0x04 }, "the key packet is sent in clear");

        var fromServer = await PeerRawAfterServerPacketAsync(server, peer, [0x55, 0x66]);
        clientCipher.Decrypt(fromServer).Should().BeTrue();
        fromServer.Should().Equal(0x55, 0x66);

        var echo = new byte[] { 0x01, 99, 0, 0, 0 };
        clientCipher.Encrypt(echo);
        await peer.SendAsync(Peer.Frame(echo));

        await Wait.UntilAsync(() => server.Recorder.Count == 1);
        server.Recorder.Values.Should().Equal(99);
    }

    private static async Task<TestClient> ClientOf(TestServer server)
    {
        await Wait.UntilAsync(() => server.Clients.Count > 0);
        return server.Clients.First();
    }

    /// <summary>Makes the server send one raw packet, then reads it from the peer.</summary>
    private static async Task<byte[]> PeerRawAfterServerPacketAsync(TestServer server, Peer peer, byte[] payload)
    {
        var client = await ClientOf(server);
        client.WritePacket(new RawPacket(payload));
        return (await peer.ReadFrameAsync())!;
    }
}
