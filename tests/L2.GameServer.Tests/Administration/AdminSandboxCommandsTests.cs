using System.Xml.Linq;
using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Sandbox;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Administration;

/// <summary>
/// The commands a sandbox session is driven with, run through the real dispatcher and the real handlers: spawn, kill, heal, resurrect, invulnerability, level,
/// target, teleport, recall, goto and the removal of the GM status. The characters and the monsters are in a test world; the rights are the shipped file's.
/// </summary>
public sealed class AdminSandboxCommandsTests
{
    private static readonly Location SandboxPoint = new(82512, 148649, -3495);

    [Fact]
    public void Spawn_places_the_requested_monsters_at_the_administrator()
    {
        using var fixture = AdminFixture.Create(Templates(), new SandboxConfig(SandboxPoint, SpawnRoster: [20583]));
        var (admin, notifier) = fixture.Player();

        fixture.Run(admin, "admin_spawn 20583 2").Should().BeTrue();

        var monsters = fixture.World.Registry.Objects.OfType<Attackable>().ToList();
        monsters.Should().HaveCount(2);
        monsters.Should().OnlyContain(monster => monster.TemplateId == 20583);
        monsters.Should().OnlyContain(monster => monster.InstanceId == admin.InstanceId);
        notifier.Messages.Should().Contain(message => message.Contains("Spawned 2"));
    }

    [Fact]
    public void Spawn_finds_a_template_by_its_name_when_the_name_has_spaces()
    {
        using var fixture = AdminFixture.Create(Templates(), new SandboxConfig(SandboxPoint));
        var (admin, _) = fixture.Player();

        fixture.Run(admin, "admin_spawn Test mob 20583 1").Should().BeTrue();

        fixture.World.Registry.Objects.OfType<Attackable>().Should().ContainSingle().Which.TemplateId.Should().Be(20583);
    }

    [Fact]
    public void Spawn_refuses_a_template_outside_the_configured_roster()
    {
        using var fixture = AdminFixture.Create(Templates(), new SandboxConfig(SandboxPoint, SpawnRoster: [20583]));
        var (admin, notifier) = fixture.Player();

        fixture.Run(admin, "admin_spawn 30000").Should().BeFalse();

        notifier.Messages.Should().ContainSingle().Which.Should().Contain("SpawnRoster");
        fixture.World.Registry.Objects.OfType<Attackable>().Should().BeEmpty();
    }

    [Fact]
    public void Spawn_refuses_an_npc_type_the_sandbox_does_not_spawn()
    {
        using var fixture = AdminFixture.Create(Templates(), new SandboxConfig(SandboxPoint));
        var (admin, notifier) = fixture.Player();

        fixture.Run(admin, "admin_spawn 30000").Should().BeFalse();

        notifier.Messages.Should().ContainSingle().Which.Should().Contain("Folk");
    }

    [Fact]
    public void Spawn_refuses_a_count_above_its_limit()
    {
        using var fixture = AdminFixture.Create(Templates(), new SandboxConfig(SandboxPoint));
        var (admin, notifier) = fixture.Player();

        fixture.Run(admin, "admin_spawn 20583 101").Should().BeFalse();

        notifier.Messages.Should().ContainSingle().Which.Should().Contain("between 1 and 100");
    }

    [Fact]
    public void Kill_kills_the_targeted_creature()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();
        var monster = Monster(fixture, admin, 20);
        admin.Target = monster;

        fixture.Run(admin, "admin_kill").Should().BeTrue();

        monster.IsDead.Should().BeTrue();
        notifier.Messages.Should().Contain(message => message.Contains("killed"));
    }

    [Fact]
    public void Kill_with_a_radius_kills_every_creature_in_it_but_not_the_administrator()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();
        var first = Monster(fixture, admin, 20);
        var second = Monster(fixture, admin, 40);

        fixture.Run(admin, "admin_kill 200").Should().BeTrue();

        first.IsDead.Should().BeTrue();
        second.IsDead.Should().BeTrue();
        admin.IsDead.Should().BeFalse();
        notifier.Messages.Should().Contain(message => message.Contains("2 creature"));
    }

    [Fact]
    public void Heal_restores_the_vitals_of_the_administrator_and_tells_the_client()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();
        admin.CurrentHp = 1;
        admin.CurrentMp = 1;
        admin.CurrentCp = 1;

        fixture.Run(admin, "admin_heal").Should().BeTrue();

        admin.CurrentHp.Should().Be(admin.MaxHp);
        admin.CurrentMp.Should().Be(admin.MaxMp);
        admin.CurrentCp.Should().Be(admin.MaxCp);
        notifier.UserInfosSent.Should().Be(1);
    }

    [Fact]
    public void Resurrect_revives_a_dead_character_and_sends_the_revive_packet()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();
        admin.Die();

        fixture.Run(admin, "admin_res").Should().BeTrue();

        admin.IsDead.Should().BeFalse();
        admin.CurrentHp.Should().Be(admin.MaxHp);
        notifier.RevivesSent.Should().Be(1);
    }

    [Fact]
    public void Invulnerability_toggles_on_the_administrator_and_reaches_the_damage_check()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();

        fixture.Run(admin, "admin_invul").Should().BeTrue();
        admin.IsInvul.Should().BeTrue();

        fixture.Run(admin, "admin_invul").Should().BeTrue();
        admin.IsInvul.Should().BeFalse();
        notifier.Messages.Should().HaveCount(2);
    }

    [Fact]
    public void Set_level_sets_the_level_the_experience_of_that_level_and_full_vitals()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();
        admin.Target = admin;

        fixture.Run(admin, "admin_set_level 2").Should().BeTrue();

        admin.Level.Should().Be(2);
        admin.Exp.Should().Be(fixture.Data.Experience.ExpForLevel(2));
        admin.CurrentHp.Should().Be(admin.MaxHp);
        notifier.UserInfosSent.Should().Be(1);
    }

    [Fact]
    public void Set_level_refuses_a_level_above_the_experience_table()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();
        admin.Target = admin;

        fixture.Run(admin, "admin_set_level 99").Should().BeFalse();

        admin.Level.Should().Be(1);
        notifier.Messages.Should().ContainSingle().Which.Should().Contain("between 1 and 2");
    }

    [Fact]
    public void Add_level_raises_a_playable_target()
    {
        using var fixture = AdminFixture.Create();
        var (admin, _) = fixture.Player();
        admin.Target = admin;

        fixture.Run(admin, "admin_add_level 1").Should().BeTrue();

        admin.Level.Should().Be(2);
    }

    [Fact]
    public void Target_selects_a_character_by_name()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player("Admin");
        var (other, _) = fixture.Player("Other");

        fixture.Run(admin, "admin_target Other").Should().BeTrue();

        admin.Target.Should().BeSameAs(other);
        notifier.Messages.Should().Contain(message => message.Contains("Other"));
    }

    [Fact]
    public void Target_reports_a_name_that_is_not_in_the_world()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();

        fixture.Run(admin, "admin_target Nobody").Should().BeFalse();

        notifier.Messages.Should().ContainSingle().Which.Should().Contain("not in the world");
    }

    [Fact]
    public void Move_to_teleports_the_administrator_and_tells_the_client()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();

        fixture.Run(admin, "admin_move_to 100 200 -300").Should().BeTrue();

        (admin.X, admin.Y, admin.Z).Should().Be((100, 200, -300));
        notifier.Teleports.Should().ContainSingle().Which.Should().Be((100, 200, -300, admin.Heading));
    }

    [Fact]
    public void Move_to_refuses_a_point_outside_the_map()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();

        fixture.Run(admin, "admin_move_to 2000000 2000000 -300").Should().BeFalse();

        notifier.Messages.Should().ContainSingle().Which.Should().Contain("outside the map");
    }

    [Fact]
    public void Teleport_to_character_moves_the_administrator_to_it()
    {
        using var fixture = AdminFixture.Create();
        var (admin, _) = fixture.Player("Admin");
        var (other, _) = fixture.Player("Other");
        other.SetXyz(100, 200, -300);

        fixture.Run(admin, "admin_teleportto Other").Should().BeTrue();

        (admin.X, admin.Y, admin.Z).Should().Be((100, 200, -300));
    }

    [Fact]
    public void Recall_moves_a_character_to_the_administrator()
    {
        using var fixture = AdminFixture.Create();
        var (admin, _) = fixture.Player("Admin");
        var (other, notifier) = fixture.Player("Other");
        admin.SetXyz(100, 200, -300);

        fixture.Run(admin, "admin_recall Other").Should().BeTrue();

        (other.X, other.Y, other.Z).Should().Be((100, 200, -300));
        notifier.Messages.Should().Contain(message => message.Contains("recalled"));
    }

    [Fact]
    public void Goto_moves_the_administrator_to_a_named_place()
    {
        using var fixture = AdminFixture.Create();
        var (admin, _) = fixture.Player();

        fixture.Run(admin, "admin_goto giran").Should().BeTrue();

        (admin.X, admin.Y, admin.Z).Should().Be((82698, 148638, -3473));
    }

    [Fact]
    public void Gm_removes_the_administrators_own_gm_status()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();

        fixture.Run(admin, "admin_gm").Should().BeTrue();

        admin.AccessLevel.Should().Be(0);
        notifier.Messages.Should().ContainSingle().Which.Should().Contain("no longer have GM status");
    }

    private static TestMonster Monster(AdminFixture fixture, Player admin, int offset)
    {
        var monster = new TestMonster(fixture.World.Registry, WorldFixture.NextObjectId(), NpcFixtures.Mob(20583));
        monster.SpawnMe(admin.X + offset, admin.Y, admin.Z);
        return monster;
    }

    /// <summary>One file with a monster and a folk NPC, as the datapack writes them.</summary>
    private static NpcTemplates Templates()
    {
        var directory = Directory.CreateTempSubdirectory("l2-admin-npcs-").FullName;
        var list = new XElement("list", NpcFixtures.Mob(20583).Source, NpcFixtures.Mob(30000, type: "Folk").Source);
        File.WriteAllText(Path.Combine(directory, "npcs.xml"), new XDocument(list).ToString());
        return NpcTemplates.Load(directory, customNpcs: false);
    }
}
