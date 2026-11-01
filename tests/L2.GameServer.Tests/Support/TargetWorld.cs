using L2.GameServer.Actors;
using L2.GameServer.Groups;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.World;

namespace L2.GameServer.Tests.Support;

/// <summary>
/// A world for the target handler tests: players, summons, parties and monsters placed by the test, and skills built from datapack values. Every
/// object is spawned in the shared world, at the point the test gives, with a heading of zero.
/// </summary>
internal sealed class TargetWorld(CombatTables? combat = null, SkillTable? skillTable = null)
{
    private readonly WorldFixture _world = WorldFixture.Create(combat: combat, skillTable: skillTable);

    public WorldRegistry Registry => _world.Registry;

    public ManualScheduler Scheduler => _world.Scheduler;

    /// <summary>Advances the world by one game tick: the clock, the movement, the effects and the casts.</summary>
    public void Step() => _world.Step();

    /// <summary>A player, spawned at the point, in the clan and with the karma given.</summary>
    public Player Player(string name, int x = 0, int y = 0, int clanId = 0, int karma = 0, int classId = 0)
    {
        var player = PlayerFixtures.Create(Registry, WorldFixture.NextObjectId(), name, clanId: clanId, karma: karma, classId: classId);
        player.SpawnMe(x, y, 0);
        return player;
    }

    /// <summary>A servitor of the owner, spawned at the point and set as the owner's summon.</summary>
    public TestServitor ServitorOf(Player owner, int x = 0, int y = 0)
    {
        var servitor = new TestServitor(Registry, WorldFixture.NextObjectId(), owner);
        servitor.SpawnMe(x, y, 0);
        owner.Summon = servitor;
        return servitor;
    }

    /// <summary>A pet of the owner, spawned at the point and set as the owner's summon.</summary>
    public TestPet PetOf(Player owner, int x = 0, int y = 0)
    {
        var pet = new TestPet(Registry, WorldFixture.NextObjectId(), owner);
        pet.SpawnMe(x, y, 0);
        owner.Summon = pet;
        return pet;
    }

    /// <summary>A monster in the clans given, spawned at the point.</summary>
    public TestMonster Monster(int x, int y, params string[] clans)
    {
        var id = WorldFixture.NextObjectId();
        var monster = new TestMonster(Registry, id, NpcFixtures.Template(id, 40, "Monster", 80, 174, clans));
        monster.SpawnMe(x, y, 0);
        return monster;
    }

    /// <summary>A party led by the leader, with the members added in order.</summary>
    public Party Party(Player leader, params Player[] members)
    {
        var party = new Party(leader, PartyDistributionType.FindersKeepers, TestParties.Default, Scheduler);
        foreach (var member in members)
        {
            party.AddMember(member);
        }

        return party;
    }

    /// <summary>
    /// A skill of the given datapack target type, with the values given. The values are the datapack's names, such as <c>castRange</c> or
    /// <c>affectRange</c>, and the defaults are the reference's.
    /// </summary>
    public static Skill Skill(int id, string targetType, params (string Name, string Value)[] values) =>
        SkillFixtures.Make(SkillFixtures.Level(id, values: SkillFixtures.Values(values.Append(("targetType", targetType)).ToArray())));
}
