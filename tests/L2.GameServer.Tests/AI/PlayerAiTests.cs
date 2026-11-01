using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.AI;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.AI;

/// <summary>
/// The intelligence of a character that has no client: it walks into reach of its target, strikes it again each time its attack ends, and gives the attack up
/// when the target is dead or gone. The tests think once per game tick, as the port's task does.
/// </summary>
public sealed class PlayerAiTests
{
    [Fact]
    public void An_attack_walks_into_reach_and_strikes_the_target_again_and_again()
    {
        var fixture = WorldFixture.Create();
        var fighter = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Agent");
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        monster.CurrentHp = 1_000_000;
        fighter.SpawnMe(0, 0, 0);
        monster.SpawnMe(300, 0, 0);
        var blows = 0;
        fighter.DamageDealt += _ => blows++;
        monster.AttackAvoided += _ => blows++;

        fighter.Ai.SetIntentionAttack(monster);
        Think(fixture, fighter, ticks: 300);

        blows.Should().BeGreaterThan(3, "the character strikes again each time its attack ends, so a few blows land or miss in thirty seconds");
        fighter.X.Should().BeGreaterThan(0, "it walked towards the monster, which stands to the east");
        fighter.CalculateDistance2D(monster).Should().BeLessThan(300, "it stopped in reach of the monster");
        fighter.Ai.Intention.Should().Be(Intention.Attack);
        fighter.Ai.Target.Should().BeSameAs(monster);
    }

    [Fact]
    public void An_attack_ends_when_the_target_has_left_the_world()
    {
        var fixture = WorldFixture.Create();
        var fighter = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Agent");
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        fighter.SpawnMe(0, 0, 0);
        monster.SpawnMe(100, 0, 0);
        fighter.Ai.SetIntentionAttack(monster);

        monster.DecayMe();
        Think(fixture, fighter, ticks: 1);

        fighter.Ai.Intention.Should().Be(Intention.Idle, "there is nothing left to strike");
        fighter.Ai.Target.Should().BeNull();
    }

    [Fact]
    public void An_attack_ends_when_the_target_is_dead()
    {
        var fixture = WorldFixture.Create();
        var fighter = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Agent");
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        fighter.SpawnMe(0, 0, 0);
        monster.SpawnMe(100, 0, 0);
        fighter.Ai.SetIntentionAttack(monster);

        monster.Die();
        Think(fixture, fighter, ticks: 1);

        fighter.Ai.Intention.Should().Be(Intention.Idle);
    }

    [Fact]
    public void Clearing_the_intention_stops_the_attack_at_the_next_think()
    {
        var fixture = WorldFixture.Create();
        var fighter = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Agent");
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        monster.CurrentHp = 1_000_000;
        fighter.SpawnMe(0, 0, 0);
        monster.SpawnMe(30, 0, 0);
        fighter.Ai.SetIntentionAttack(monster);
        Think(fixture, fighter, ticks: 3);

        fighter.Ai.SetIntentionIdle();
        var endBefore = fighter.Attacks.AttackEndTick;
        Think(fixture, fighter, ticks: 20);

        fighter.Ai.Intention.Should().Be(Intention.Idle);
        fighter.Ai.Target.Should().BeNull();
        fighter.Attacks.AttackEndTick.Should().Be(endBefore, "an idle character starts no new attack");
    }

    /// <summary>Runs the world a number of game ticks, and asks the character to think on each one, as its task does.</summary>
    private static void Think(WorldFixture fixture, Player character, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            character.Ai.Think();
            fixture.Step();
        }
    }
}
