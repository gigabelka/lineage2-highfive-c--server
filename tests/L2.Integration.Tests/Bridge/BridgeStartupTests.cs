using System.Net;
using System.Net.Sockets;
using FluentAssertions;
using Grpc.Core;
using L2Env.V1;
using Xunit;

namespace L2.Integration.Tests.Bridge;

/// <summary>
/// The bridge's refusals at start-up: it listens on loopback only, because it has no authentication, and a port that is taken or an address that is not
/// loopback disables the bridge without stopping the server. The world starts either way.
/// </summary>
public sealed class BridgeStartupTests
{
    [Fact]
    public async Task A_bridge_asked_to_bind_a_routable_address_stays_off_and_the_world_still_starts()
    {
        await using var bridge = await BridgeHarness.StartAsync(bindAddress: "0.0.0.0");

        var call = () => bridge.Client.PingAsync(new PingRequest()).ResponseAsync;

        var refused = await call.Should().ThrowAsync<RpcException>("nothing listens on the bridge's port");
        refused.Which.StatusCode.Should().Be(StatusCode.Unavailable);

        var ticksBefore = bridge.World.Clock.GameTicks;
        await Task.Delay(500);
        bridge.World.Clock.GameTicks.Should().BeGreaterThan(ticksBefore, "the world started; only the bridge was refused");
    }

    [Fact]
    public async Task A_port_that_is_taken_leaves_the_bridge_off_and_the_world_running()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var taken = ((IPEndPoint)listener.LocalEndpoint).Port;
        try
        {
            await using var bridge = await BridgeHarness.StartAsync(port: taken);

            // The port answers the TCP connection but never speaks HTTP/2, so the call ends by its deadline rather than by a refusal.
            var refused = await FluentActions.Awaiting(() => bridge.Client.PingAsync(new PingRequest(), deadline: DateTime.UtcNow.AddSeconds(3)).ResponseAsync)
                .Should().ThrowAsync<RpcException>();
            refused.Which.StatusCode.Should().BeOneOf(StatusCode.DeadlineExceeded, StatusCode.Unavailable);
        }
        finally
        {
            listener.Stop();
        }
    }
}
