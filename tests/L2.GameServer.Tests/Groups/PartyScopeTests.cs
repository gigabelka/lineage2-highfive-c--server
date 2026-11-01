using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Groups;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Groups;

public sealed class PartyScopeTests
{
    private readonly WorldFixture _world = WorldFixture.Create();

    private Player NewPlayer(string name, int x = 0)
    {
        var player = PlayerFixtures.Create(_world.Registry, WorldFixture.NextObjectId(), name);
        player.SpawnMe(x, 0, 0);
        return player;
    }

    [Fact]
    public void The_party_scope_reaches_the_living_members_in_range_of_the_origin()
    {
        var caster = NewPlayer("Caster");
        var near = NewPlayer("Near", x: 100);
        var far = NewPlayer("Far", x: 5000);
        var fallen = NewPlayer("Fallen", x: 0);
        fallen.Die();
        var party = new Party(caster, PartyDistributionType.FindersKeepers, TestParties.Default, _world.Scheduler);
        party.AddMember(near);
        party.AddMember(far);
        party.AddMember(fallen);

        var targets = PartyScope.Targets(caster, caster, range: 1500);

        targets.Should().Equal(caster, near);
    }

    [Fact]
    public void Without_a_party_the_scope_reaches_the_caster_only_when_it_is_alive_and_in_range_of_the_origin()
    {
        var caster = NewPlayer("Caster", x: 5000);
        var origin = NewPlayer("Origin");

        PartyScope.Targets(caster, origin, range: 1500).Should().BeEmpty("the caster is out of range");
        PartyScope.Targets(caster, origin, range: 10_000).Should().Equal(new[] { caster });

        caster.Die();
        PartyScope.Targets(caster, origin, range: 10_000).Should().BeEmpty("a dead caster is not reached");
    }
}
