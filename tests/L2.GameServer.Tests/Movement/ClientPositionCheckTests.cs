using FluentAssertions;
using L2.GameServer.Movement;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Movement;

/// <summary>The decisions on a reported position, one per branch of the reference's packet handler.</summary>
public sealed class ClientPositionCheckTests
{
    private const double MoveSpeed = 100;

    private static readonly Location Server = new(1000, 1000, 0, Heading: 500);

    [Fact]
    public void A_small_gap_is_accepted_without_a_correction()
    {
        var check = ClientPositionCheck.Check(Server, clientX: 1010, clientY: 1005, clientZ: 0, lastClientZ: 0, MoveSpeed);

        check.Should().Be(new PositionCheck(Dropped: false, RestoreLastServerPosition: false, SendCorrection: false, NewPosition: null));
    }

    [Fact]
    public void A_horizontal_gap_between_500_and_600_units_is_corrected_and_the_position_follows_the_client()
    {
        // 400 and 400 units: 320000 squared, between the correction and the comparison limits.
        var check = ClientPositionCheck.Check(Server, clientX: 1400, clientY: 1400, clientZ: 0, lastClientZ: 0, MoveSpeed);

        check.SendCorrection.Should().BeTrue();
        check.NewPosition.Should().Be(new Location(1400, 1400, 0, Heading: 500));
    }

    [Fact]
    public void A_horizontal_gap_of_600_units_or_more_is_not_corrected_but_the_position_still_follows_the_client()
    {
        var check = ClientPositionCheck.Check(Server, clientX: 1700, clientY: 1000, clientZ: 0, lastClientZ: 0, MoveSpeed);

        check.SendCorrection.Should().BeFalse();
        check.NewPosition.Should().Be(new Location(1700, 1000, 0, Heading: 500));
    }

    [Fact]
    public void A_height_step_is_followed_when_it_is_close_to_the_last_height_the_client_reported()
    {
        var check = ClientPositionCheck.Check(Server, clientX: 1000, clientY: 1000, clientZ: 300, lastClientZ: 250, MoveSpeed);

        check.SendCorrection.Should().BeFalse();
        check.NewPosition.Should().Be(new Location(1000, 1000, 300, Heading: 500));
    }

    [Fact]
    public void A_height_step_far_from_the_last_report_is_corrected_and_the_higher_height_is_kept()
    {
        var check = ClientPositionCheck.Check(Server, clientX: 1000, clientY: 1000, clientZ: 300, lastClientZ: -1000, MoveSpeed);

        check.SendCorrection.Should().BeTrue();
        check.NewPosition.Should().Be(new Location(1000, 1000, 300, Heading: 500));
    }

    [Fact]
    public void A_height_outside_the_valid_range_asks_for_the_last_server_position()
    {
        var check = ClientPositionCheck.Check(Server, clientX: 1000, clientY: 1000, clientZ: 25000, lastClientZ: 0, MoveSpeed);

        check.RestoreLastServerPosition.Should().BeTrue();
        check.NewPosition.Should().BeNull();
    }

    [Fact]
    public void An_empty_position_from_the_client_is_dropped_while_the_character_is_elsewhere()
    {
        var check = ClientPositionCheck.Check(Server, clientX: 0, clientY: 0, clientZ: 0, lastClientZ: 0, MoveSpeed);

        check.Dropped.Should().BeTrue();
        check.NewPosition.Should().BeNull();
    }
}
