using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace L2.GameServer.Tests.Actors;

/// <summary>
/// The regeneration task: a creature whose vital is below its maximum gets it back three seconds after it dropped, and a creature that is dead or full is
/// left alone. The amounts themselves are the formulas of <see cref="Formulas"/>; the tests here check that the task applies them, when, and to whom.
/// </summary>
public sealed class RegenerationTaskManagerTests
{
    [Fact]
    public void A_character_below_its_maximum_gets_its_hp_mp_and_cp_back_three_seconds_after_it_dropped()
    {
        var fixture = WorldFixture.Create();
        var tasks = Regeneration(fixture);
        var player = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Fighter");
        player.CurrentHp = 50;
        player.CurrentMp = 25;
        player.CurrentCp = 30;
        player.SpawnMe(0, 0, 0);

        Run(fixture, tasks, 1);
        tasks.PendingCount.Should().Be(1, "the task notes the drop and counts three seconds from it");
        Run(fixture, tasks, 29);
        player.CurrentHp.Should().Be(50, "the first step is three seconds after the drop, not before");

        Run(fixture, tasks, 1);

        player.CurrentHp.Should().BeApproximately(50 + Formulas.CalcHpRegen(player), 1e-9);
        player.CurrentMp.Should().BeApproximately(25 + Formulas.CalcMpRegen(player), 1e-9);
        player.CurrentCp.Should().BeApproximately(30 + Formulas.CalcCpRegen(player), 1e-9);
    }

    [Fact]
    public void A_character_at_its_maximum_is_not_held_by_the_task_and_counts_afresh_after_it_drops()
    {
        var fixture = WorldFixture.Create();
        var tasks = Regeneration(fixture);
        var player = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Fighter");
        player.CurrentHp = player.MaxHp;
        player.CurrentMp = player.MaxMp;
        player.CurrentCp = player.MaxCp;
        player.SpawnMe(0, 0, 0);

        Run(fixture, tasks, 1);
        tasks.PendingCount.Should().Be(0, "nothing is due for a character at its maximum");
        Run(fixture, tasks, 30);
        player.CurrentHp.Should().Be(player.MaxHp);

        player.CurrentHp = player.MaxHp - 10;
        Run(fixture, tasks, 1);
        tasks.PendingCount.Should().Be(1);
        Run(fixture, tasks, 30);

        player.CurrentHp.Should().BeApproximately(player.MaxHp - 10 + Formulas.CalcHpRegen(player), 1e-9);
    }

    [Fact]
    public void A_dead_character_is_not_regenerated()
    {
        var fixture = WorldFixture.Create();
        var tasks = Regeneration(fixture);
        var player = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Fighter");
        player.CurrentHp = 10;
        player.SpawnMe(0, 0, 0);
        player.Die();

        Run(fixture, tasks, 31);

        player.CurrentHp.Should().Be(0);
        tasks.PendingCount.Should().Be(0, "a dead creature leaves the task");
    }

    [Fact]
    public void A_monster_regenerates_its_hp_and_mp_and_stops_at_its_maximum()
    {
        var fixture = WorldFixture.Create();
        var tasks = Regeneration(fixture);
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        monster.CurrentHp = monster.MaxHp - 2;
        monster.CurrentMp = monster.MaxMp - 100;
        monster.SpawnMe(0, 0, 0);

        Run(fixture, tasks, 1);
        Run(fixture, tasks, 30);

        monster.CurrentHp.Should().Be(monster.MaxHp, "the step is clamped at the maximum");
        monster.CurrentMp.Should().BeApproximately(monster.MaxMp - 100 + Formulas.CalcMpRegen(monster), 1e-9);
    }

    [Fact]
    public void A_creature_that_leaves_the_world_is_forgotten()
    {
        var fixture = WorldFixture.Create();
        var tasks = Regeneration(fixture);
        var player = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Fighter");
        player.CurrentHp = 10;
        player.SpawnMe(0, 0, 0);

        Run(fixture, tasks, 1);
        tasks.PendingCount.Should().Be(1);

        player.DecayMe();
        Run(fixture, tasks, 1);

        tasks.PendingCount.Should().Be(0, "the set must not grow with the objects that come and go");
    }

    private static RegenerationTaskManager Regeneration(WorldFixture fixture) =>
        new(fixture.Scheduler, fixture.Registry.Clock, fixture.Registry, NullLogger<RegenerationTaskManager>.Instance);

    /// <summary>Advances the world by the given number of game ticks, running the regeneration task after each one as the scheduler would.</summary>
    private static void Run(WorldFixture fixture, RegenerationTaskManager tasks, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            fixture.Step();
            tasks.Tick();
        }
    }
}
