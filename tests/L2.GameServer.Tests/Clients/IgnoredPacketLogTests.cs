using FluentAssertions;
using L2.GameServer.Clients;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Clients;

public sealed class IgnoredPacketLogTests
{
    [Fact]
    public void A_packet_is_logged_once_for_each_packet_and_reason()
    {
        var logger = new RecordingLogger<IgnoredPacketLog>();
        var log = new IgnoredPacketLog(logger);

        log.Record("0x33", "unknown");
        log.Record("0x33", "unknown");
        log.Record("0x33", "sent in the Connected state");
        log.Record("0x34", "unknown");
        log.Record("0x34", "unknown");

        logger.Messages.Should().HaveCount(3, "the same packet with a new reason, and a new packet, are each logged once");
        logger.Messages[0].Should().Contain("0x33").And.Contain("unknown");
    }
}
