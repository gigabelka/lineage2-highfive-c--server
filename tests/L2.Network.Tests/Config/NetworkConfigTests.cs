using System.Threading;
using FluentAssertions;
using L2.Commons.Config;
using L2.Network.Config;
using Xunit;

namespace L2.Network.Tests.Config;

public sealed class NetworkConfigTests
{
    [Fact]
    public void Values_are_read_from_the_section_keys()
    {
        var ini = IniConfigReader.Parse("""
            ShutdownWaitTime = 7
            ThreadPriority = 9
            DropPackets = True
            DropPacketThreshold = 2500
            ThreadPoolSize = 3
            PacketBacklog = 64
            ListenBacklog = 8
            """);

        var config = NetworkConfig.From(ini);

        config.ShutdownWaitTime.Should().Be(TimeSpan.FromSeconds(7));
        config.ThreadPriority.Should().Be(ThreadPriority.Highest);
        config.DropPackets.Should().BeTrue();
        config.DropPacketThreshold.Should().Be(2500);
        config.ThreadPoolSize.Should().Be(3);
        config.PacketBacklog.Should().Be(64);
        config.ListenBacklog.Should().Be(8);
    }

    [Fact]
    public void Missing_keys_fall_back_to_the_reference_defaults()
    {
        var config = NetworkConfig.From(IniConfigReader.Parse(string.Empty));

        config.ShutdownWaitTime.Should().Be(TimeSpan.FromSeconds(5));
        config.ThreadPriority.Should().Be(ThreadPriority.Normal);
        config.DropPackets.Should().BeFalse();
        config.DropPacketThreshold.Should().Be(250);
        config.ThreadPoolSize.Should().Be(2);
        config.PacketBacklog.Should().Be(256);
        config.ListenBacklog.Should().Be(100);
    }

    [Theory]
    [InlineData(1, ThreadPriority.Lowest)]
    [InlineData(3, ThreadPriority.BelowNormal)]
    [InlineData(5, ThreadPriority.Normal)]
    [InlineData(7, ThreadPriority.AboveNormal)]
    [InlineData(10, ThreadPriority.Highest)]
    public void Reference_priority_scale_maps_onto_thread_priorities(int value, ThreadPriority expected)
    {
        var config = NetworkConfig.From(IniConfigReader.Parse($"ThreadPriority = {value}"));

        config.ThreadPriority.Should().Be(expected);
    }

    [Fact]
    public void A_pool_size_below_one_means_processor_count_times_four()
    {
        var automatic = NetworkConfig.From(IniConfigReader.Parse("ThreadPoolSize = 0"));
        var fixedSize = NetworkConfig.From(IniConfigReader.Parse("ThreadPoolSize = 3"));

        automatic.ResolveThreadPoolSize(8).Should().Be(32);
        fixedSize.ResolveThreadPoolSize(8).Should().Be(3);
    }

    [Fact]
    public void A_backlog_below_one_is_raised_to_one()
    {
        var config = NetworkConfig.From(IniConfigReader.Parse("PacketBacklog = 0"));

        config.PacketBacklog.Should().Be(1, "a zero-capacity mailbox could never accept a packet");
    }
}
