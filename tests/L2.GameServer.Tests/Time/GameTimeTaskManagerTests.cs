using FluentAssertions;
using L2.GameServer.Tests.Support;
using L2.GameServer.Time;
using Xunit;

namespace L2.GameServer.Tests.Time;

public sealed class GameTimeTaskManagerTests
{
    [Fact]
    public void At_local_midnight_the_in_game_day_starts_at_zero_and_it_is_night()
    {
        var fixture = WorldFixture.Create();
        var clock = fixture.Registry.Clock;

        clock.Tick();

        clock.GameTicks.Should().Be(0);
        clock.GameTime.Should().Be(0);
        clock.IsNight.Should().BeTrue();
    }

    [Fact]
    public void One_tick_is_100_milliseconds_and_ten_ticks_make_a_real_second()
    {
        var fixture = WorldFixture.Create();
        var clock = fixture.Registry.Clock;

        fixture.Time.Advance(TimeSpan.FromMilliseconds(100));
        clock.Tick();
        clock.GameTicks.Should().Be(1);

        fixture.Time.Advance(TimeSpan.FromSeconds(1));
        clock.Tick();
        clock.GameTicks.Should().Be(11);
    }

    [Fact]
    public void One_in_game_minute_is_ten_real_seconds_and_one_in_game_hour_is_ten_real_minutes()
    {
        var fixture = WorldFixture.Create();
        var clock = fixture.Registry.Clock;

        fixture.Time.Advance(TimeSpan.FromSeconds(10));
        clock.Tick();
        clock.GameTime.Should().Be(1);

        fixture.Time.Advance(TimeSpan.FromMinutes(10) - TimeSpan.FromSeconds(10));
        clock.Tick();
        clock.GameHour.Should().Be(1);
        clock.GameMinute.Should().Be(0);
    }

    [Fact]
    public void The_in_game_day_lasts_four_real_hours_and_then_starts_again()
    {
        var fixture = WorldFixture.Create();
        var clock = fixture.Registry.Clock;

        fixture.Time.Advance(TimeSpan.FromHours(4));
        clock.Tick();

        clock.GameTicks.Should().Be(GameTimeTaskManager.TicksPerIgDay);
        clock.GameTime.Should().Be(0);
    }

    [Fact]
    public void Six_in_game_hours_pass_in_one_real_hour_and_the_day_begins_at_six()
    {
        var fixture = WorldFixture.Create();
        var clock = fixture.Registry.Clock;

        fixture.Time.Advance(TimeSpan.FromHours(1));
        clock.Tick();

        clock.GameHour.Should().Be(6);
        clock.IsNight.Should().BeFalse();
    }

    [Fact]
    public void The_night_change_is_raised_once_per_change_in_the_order_the_day_brings_them()
    {
        var fixture = WorldFixture.Create();
        var clock = fixture.Registry.Clock;
        var changes = new List<bool>();
        clock.NightChanged += changes.Add;

        clock.Tick();
        clock.Tick();
        fixture.Time.Advance(TimeSpan.FromHours(1));
        clock.Tick();
        fixture.Time.Advance(TimeSpan.FromHours(3));
        clock.Tick();

        changes.Should().Equal(true, false, true);
    }

    [Fact]
    public void The_tick_does_not_move_when_no_time_has_passed()
    {
        var fixture = WorldFixture.Create();
        var clock = fixture.Registry.Clock;
        fixture.Time.Advance(TimeSpan.FromSeconds(5));
        clock.Tick();
        var ticks = clock.GameTicks;

        clock.Tick();

        clock.GameTicks.Should().Be(ticks);
    }
}
