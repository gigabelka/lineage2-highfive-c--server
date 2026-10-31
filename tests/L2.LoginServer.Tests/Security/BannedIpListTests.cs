using System.Globalization;
using System.Net;
using FluentAssertions;
using L2.LoginServer.Security;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace L2.LoginServer.Tests.Security;

public sealed class BannedIpListTests
{
    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-01-01T00:00:00Z", CultureInfo.InvariantCulture);

    [Fact]
    public void A_wildcard_entry_bans_the_addresses_of_its_block()
    {
        var bans = new BannedIpList(new FakeTimeProvider(Start));
        bans.BanFor(IPAddress.Parse("10.1.2.0"), TimeSpan.FromMinutes(1));

        bans.IsBanned(IPAddress.Parse("10.1.2.99")).Should().BeTrue("the entry 10.1.2.0 covers the whole last octet");
        bans.IsBanned(IPAddress.Parse("10.1.3.99")).Should().BeFalse();
    }

    [Fact]
    public void A_ban_ends_when_its_duration_has_passed()
    {
        var time = new FakeTimeProvider(Start);
        var bans = new BannedIpList(time);
        bans.BanFor(IPAddress.Parse("10.1.2.3"), TimeSpan.FromMinutes(1));

        time.Advance(TimeSpan.FromMinutes(2));

        bans.IsBanned(IPAddress.Parse("10.1.2.3")).Should().BeFalse();
    }

    [Fact]
    public void A_later_ban_does_not_extend_an_existing_one()
    {
        var time = new FakeTimeProvider(Start);
        var bans = new BannedIpList(time);
        bans.BanFor(IPAddress.Parse("10.1.2.3"), TimeSpan.FromMinutes(1));
        bans.BanFor(IPAddress.Parse("10.1.2.3"), TimeSpan.FromMinutes(10));

        time.Advance(TimeSpan.FromMinutes(2));

        bans.IsBanned(IPAddress.Parse("10.1.2.3")).Should().BeFalse();
    }

    [Fact]
    public void The_file_gives_timed_bans_and_permanent_ones()
    {
        var path = Path.Combine(Path.GetTempPath(), $"banned-{Guid.NewGuid():N}.cfg");
        File.WriteAllText(path, "# comment\n10.0.0.1\n10.0.0.2 60000\n");
        try
        {
            var time = new FakeTimeProvider(Start);
            var bans = BannedIpList.Load(path, time);

            time.Advance(TimeSpan.FromMinutes(2));

            bans.IsBanned(IPAddress.Parse("10.0.0.1")).Should().BeTrue("a line without a duration is permanent");
            bans.IsBanned(IPAddress.Parse("10.0.0.2")).Should().BeFalse("its one minute has passed");
        }
        finally
        {
            File.Delete(path);
        }
    }

    [Fact]
    public void A_missing_file_gives_an_empty_list()
    {
        var bans = BannedIpList.Load(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N")), new FakeTimeProvider(Start));

        bans.IsBanned(IPAddress.Parse("10.0.0.1")).Should().BeFalse();
    }
}
