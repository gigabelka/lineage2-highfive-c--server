using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Actors;

/// <summary>
/// The hate list is read by the monster's thinking and written by the attacks, and the scheduler runs those on different threads. A read that meets a write
/// must not fail: the thinking of a monster failed when an attack landed while the monster was choosing its target.
/// </summary>
public sealed class AggroListTests
{
    [Fact]
    public async Task MostHated_does_not_fail_while_another_thread_adds_and_removes_attackers()
    {
        var fixture = WorldFixture.Create();
        var owner = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Mob(20583));
        var attackers = Enumerable.Range(0, 64).Select(_ => (Creature)new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Mob(20583))).ToArray();
        var list = new AggroList();

        var writer = Task.Run(() =>
        {
            for (var round = 0; round < 100_000; round++)
            {
                var attacker = attackers[round % attackers.Length];
                list.Remove(attacker);
                list.Add(attacker, 10, 1);
            }
        });
        var reader = Task.Run(() =>
        {
            while (!writer.IsCompleted)
            {
                list.MostHated(owner);
            }
        });

        var run = async () => await Task.WhenAll(writer, reader);
        await run.Should().NotThrowAsync();
    }
}
