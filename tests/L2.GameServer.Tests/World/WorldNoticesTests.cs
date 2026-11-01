using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Combat;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.World;

/// <summary>
/// The notices of the whole world: the damage of a physical attack that landed, and the deaths, each with its attacker and its target. The bridge's event log
/// reads them, so a landed hit and a death must each be raised once, on the world, whatever creature they involve.
/// </summary>
public sealed class WorldNoticesTests
{
    [Fact]
    public void A_landed_hit_is_raised_on_the_world_with_its_attacker_and_its_target()
    {
        var fixture = WorldFixture.Create();
        var fighter = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Striker");
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        monster.CurrentHp = 1_000_000;
        fighter.SpawnMe(0, 0, 0);
        monster.SpawnMe(30, 0, 0);
        monster.SetHeading(0x8000);
        var notices = new List<DamageNotice>();
        fixture.Registry.Notices.DamageDealt += notices.Add;

        // A miss raises no damage notice, so the fighter swings until one hit has landed.
        for (var swing = 0; swing < 60 && notices.Count == 0; swing++)
        {
            AttackFlow.Start(fighter, monster);
            for (var tick = 0; tick < 12; tick++)
            {
                fixture.Step();
            }
        }

        notices.Should().ContainSingle("one hit landed and was raised once on the world");
        notices[0].Attacker.Should().BeSameAs(fighter);
        notices[0].Target.Should().BeSameAs(monster);
    }

    [Fact]
    public void A_death_is_raised_on_the_world_with_the_creature_whose_damage_killed_it()
    {
        var fixture = WorldFixture.Create();
        var fighter = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Killer");
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        monster.CurrentHp = 1;
        fighter.SpawnMe(0, 0, 0);
        monster.SpawnMe(30, 0, 0);
        monster.SetHeading(0x8000);
        var deaths = new List<DeathNotice>();
        fixture.Registry.Notices.CreatureDied += deaths.Add;

        for (var swing = 0; swing < 60 && !monster.IsDead; swing++)
        {
            AttackFlow.Start(fighter, monster);
            for (var tick = 0; tick < 12; tick++)
            {
                fixture.Step();
            }
        }

        monster.IsDead.Should().BeTrue();
        deaths.Should().ContainSingle("the death is raised once, when the monster dies");
        deaths[0].Target.Should().BeSameAs(monster);
        deaths[0].Killer.Should().BeSameAs(fighter);
    }

    [Fact]
    public void A_death_with_no_attacker_is_raised_with_no_killer()
    {
        var fixture = WorldFixture.Create();
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        monster.SpawnMe(0, 0, 0);
        var deaths = new List<DeathNotice>();
        fixture.Registry.Notices.CreatureDied += deaths.Add;

        monster.Die();
        monster.Die();

        deaths.Should().ContainSingle("a creature that is dead is not killed again");
        deaths[0].Killer.Should().BeNull();
        deaths[0].Target.Should().BeSameAs(monster);
    }
}
