using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Combat;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.CombatTests;

/// <summary>
/// The hit task: a creature that starts an attack is held by the task until its hit has landed, and the task lands the hit on the tick the hit is due. An
/// attack that is refused is never held, so nothing waits for a hit that will not come.
/// </summary>
public sealed class HitTaskManagerTests
{
    [Fact]
    public void A_started_attack_is_held_by_the_task_until_its_hit_lands_on_the_tick_it_is_due()
    {
        var (fixture, fighter, monster) = MeleeFight();

        AttackFlow.Start(fighter, monster).Started.Should().BeTrue();
        fighter.Attacks.Hit.Should().NotBeNull("the hit is pending until its tick");
        fixture.Registry.Hits.AttackerCount.Should().Be(0, "the task takes the creature on its next tick, not at the start");

        Step(fixture, 1);
        fixture.Registry.Hits.AttackerCount.Should().Be(1, "the task holds the attacker while its hit is pending");

        Step(fixture, 4);
        fighter.Attacks.Hit.Should().BeNull("the hit was due on the fifth tick, and the task landed it");
        fixture.Registry.Hits.AttackerCount.Should().Be(0, "a creature with no hit pending leaves the task");
    }

    [Fact]
    public void A_refused_attack_is_never_held_by_the_task()
    {
        var (fixture, fighter, monster) = MeleeFight(distance: 500);

        AttackFlow.Start(fighter, monster).Refusal.Should().Be(AttackRefusal.OutOfRange);
        Step(fixture, 3);

        fixture.Registry.Hits.AttackerCount.Should().Be(0);
    }

    private static void Step(WorldFixture fixture, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            fixture.Step();
        }
    }

    /// <summary>A fighter in melee range of a monster, which does not die in the test.</summary>
    private static (WorldFixture Fixture, Player Fighter, TestMonster Monster) MeleeFight(int distance = 30)
    {
        var fixture = WorldFixture.Create();
        var fighter = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Fighter");
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        monster.CurrentHp = 1_000_000;
        fighter.SpawnMe(0, 0, 0);
        monster.SpawnMe(distance, 0, 0);
        monster.SetHeading(0x8000);
        return (fixture, fighter, monster);
    }
}
