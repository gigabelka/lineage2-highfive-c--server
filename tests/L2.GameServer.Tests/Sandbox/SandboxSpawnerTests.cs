using System.Xml.Linq;
using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Instances;
using L2.GameServer.Sandbox;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Sandbox;

/// <summary>
/// The on-demand spawn of the sandbox: a template's type decides the class of the monster, a point and an instance place it, its spawn point is kept, its
/// delay before it attacks is started, and a monster in an instance is not seen from the shared world. The templates are written to a directory for each
/// test, as the datapack writes them.
/// </summary>
public sealed class SandboxSpawnerTests
{
    /// <summary>The Timak Outpost point the trainer's profiles use, from PLAN.md.</summary>
    private const int TimakX = 72300;
    private const int TimakY = 81100;
    private const int TimakZ = -3474;

    /// <summary>The sandbox start point of Giran, and the Timak Outpost point the trainer's profiles use.</summary>
    [Theory]
    [InlineData(82512, 148649, -3495)]
    [InlineData(TimakX, TimakY, TimakZ)]
    public void A_monster_template_spawns_a_monster_at_the_point_with_its_spawn_point_kept(int x, int y, int z)
    {
        var (fixture, spawner) = Setup();

        var npc = spawner.Spawn(20583, x, y, z);

        npc.Should().BeOfType<Monster>();
        npc.IsSpawned.Should().BeTrue();
        npc.X.Should().Be(x);
        npc.Y.Should().Be(y);
        npc.SpawnPoint.Should().Be(new Location(x, y, z));
        fixture.Registry.AttackableTasks.Count.Should().Be(1, "the monster thinks from now on");
    }

    [Fact]
    public void A_raid_boss_and_a_grand_boss_and_a_guard_are_spawned_with_their_own_classes()
    {
        var (_, spawner) = Setup();

        spawner.Spawn(29001, 0, 0, 0).Should().BeOfType<RaidBoss>().Which.IsRaid.Should().BeTrue();
        spawner.Spawn(29002, 0, 0, 0).Should().BeOfType<GrandBoss>();
        spawner.Spawn(30001, 0, 0, 0).Should().BeOfType<Guard>();
    }

    [Fact]
    public void A_monster_spawned_with_a_delay_before_it_attacks_has_a_negative_global_aggro_for_a_few_thinks()
    {
        var (_, spawner) = Setup();

        var npc = spawner.Spawn(20583, 0, 0, 0);

        npc.Ai.GlobalAggro.Should().BeInRange(-8, -4, "the delay of four to eight thinks is rolled when the monster spawns");
    }

    [Fact]
    public void An_id_the_datapack_does_not_have_is_refused()
    {
        var (_, spawner) = Setup();

        var act = () => spawner.Spawn(99999, 0, 0, 0);

        act.Should().Throw<ArgumentException>().WithMessage("*99999*");
    }

    [Fact]
    public void A_folk_template_is_refused_because_the_sandbox_does_not_spawn_folk()
    {
        var (_, spawner) = Setup();

        var act = () => spawner.Spawn(30000, 0, 0, 0);

        act.Should().Throw<NotSupportedException>().WithMessage("*Folk*");
    }

    [Fact]
    public void A_monster_spawned_in_an_instance_is_not_seen_from_the_shared_world_and_is_seen_inside_it()
    {
        var (fixture, spawner) = Setup();
        fixture.Registry.AddInstance(new InstanceWorld(300000, pvp: false, exitLocation: null));
        var outside = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Outside");
        var inside = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Inside");
        outside.SpawnMe(0, 0, 0);
        inside.SpawnMe(0, 0, 0, instanceId: 300000);

        var npc = spawner.Spawn(20583, 0, 0, 0, instanceId: 300000);

        npc.InstanceId.Should().Be(300000);
        WorldRegistry.GetVisibleObjects<Attackable>(outside).Should().BeEmpty("the monster is in another instance");
        WorldRegistry.GetVisibleObjects<Attackable>(inside).Should().ContainSingle().Which.Should().BeSameAs(npc);
    }

    [Fact]
    public void The_monster_of_a_spawn_takes_the_object_id_its_source_gives()
    {
        var (_, spawner) = Setup(nextId: () => 424242);

        spawner.Spawn(20583, 0, 0, 0).ObjectId.Should().Be(424242);
    }

    private static (WorldFixture Fixture, SandboxSpawner Spawner) Setup(Func<int>? nextId = null)
    {
        var fixture = WorldFixture.Create();
        var templates = Templates();
        var spawner = new SandboxSpawner(fixture.Registry, templates, nextId ?? WorldFixture.NextObjectId);
        return (fixture, spawner);
    }

    /// <summary>The templates of the tests, one file with a monster, a raid boss, a grand boss, a guard and a folk NPC.</summary>
    private static NpcTemplates Templates()
    {
        var directory = Directory.CreateTempSubdirectory("l2-sandbox-npcs-").FullName;
        var list = new XElement("list",
            NpcFixtures.Mob(20583).Source,
            NpcFixtures.Mob(29001, type: "RaidBoss").Source,
            NpcFixtures.Mob(29002, type: "GrandBoss").Source,
            NpcFixtures.Mob(30001, type: "Guard").Source,
            NpcFixtures.Mob(30000, type: "Folk").Source);
        File.WriteAllText(Path.Combine(directory, "npcs.xml"), new XDocument(list).ToString());
        return NpcTemplates.Load(directory, customNpcs: false);
    }
}
