using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.World;

namespace L2.GameServer.Tests.Support;

/// <summary>
/// A servitor for the tests: a summon that says it is one, with the stats of a monster. The summons of the datapack come with M10a, and until then a test
/// makes its own.
/// </summary>
internal sealed class TestServitor(WorldRegistry registry, int objectId, Player owner)
    : Summon(registry, objectId, $"Servitor of {owner.Name}", owner, NpcBaseStats.From(NpcFixtures.Template(objectId)), owner.Level)
{
    public override bool IsServitor => true;
}

/// <summary>A pet for the tests, as <see cref="TestServitor"/> is a servitor.</summary>
internal sealed class TestPet(WorldRegistry registry, int objectId, Player owner)
    : Summon(registry, objectId, $"Pet of {owner.Name}", owner, NpcBaseStats.From(NpcFixtures.Template(objectId)), owner.Level)
{
    public override bool IsPet => true;
}
