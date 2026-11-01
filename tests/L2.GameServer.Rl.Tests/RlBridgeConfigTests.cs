using FluentAssertions;
using L2.Commons.Config;
using Xunit;

namespace L2.GameServer.Rl.Tests;

/// <summary>The bridge's settings, from <c>Custom/RlBridge.ini</c>: the keys and the defaults of the reference, which the Python side depends on.</summary>
public sealed class RlBridgeConfigTests
{
    [Fact]
    public void An_empty_file_gives_the_reference_defaults_and_keeps_the_bridge_off()
    {
        var config = RlBridgeConfig.From(IniConfigReader.Parse(string.Empty));

        config.Should().BeEquivalentTo(new RlBridgeConfig(
            Enabled: false,
            BindAddress: "127.0.0.1",
            Port: 50051,
            ObservationRadius: 1500,
            MaxNeighbors: 32,
            DefaultTickMs: 200,
            AgentAccount: "rl_agents",
            HomeScatter: 150));
    }

    [Fact]
    public void The_keys_are_read_as_the_trainer_writes_them()
    {
        var config = RlBridgeConfig.From(IniConfigReader.Parse("Enabled = True\nBindAddress = 127.0.0.1\nPort = 50052\nDefaultTickMs = 100"));

        config.Enabled.Should().BeTrue();
        config.Port.Should().Be(50052);
        config.DefaultTickMs.Should().Be(100);
    }
}
