using System.Globalization;
using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Administration;

/// <summary>
/// The commands of M12b beyond the sandbox set, run through the real dispatcher and the real handlers: the items, the experience and SP, the character pages,
/// the buffs and skills, the kick, the access level, the instances, the messages and the reports.
/// </summary>
public sealed class AdminWorldToolsTests
{
    [Fact]
    public void Destroy_items_keeps_what_is_worn_unless_the_command_names_all()
    {
        using var fixture = AdminFixture.Create();
        var (admin, _) = fixture.Player();
        var sword = admin.Inventory.AddItem(fixture.Data.Items.Find(2369)!, 1);
        admin.Inventory.Equip(sword).Should().BeTrue();
        admin.Inventory.AddItem(fixture.Data.Items.Find(5588)!, 1);

        fixture.Run(admin, "admin_destroy_items").Should().BeTrue();

        admin.Inventory.Items.Should().ContainSingle().Which.Should().BeSameAs(sword);

        fixture.Run(admin, "admin_destroy_all_items").Should().BeTrue();

        admin.Inventory.Items.Should().BeEmpty();
    }

    [Fact]
    public void Add_exp_sp_raises_the_level_and_remove_exp_sp_lowers_it()
    {
        using var fixture = AdminFixture.Create();
        var (admin, _) = fixture.Player();
        var (target, _) = fixture.Player("Trainee");
        admin.Target = target;

        fixture.Run(admin, "admin_add_exp_sp 68 25").Should().BeTrue();

        target.Exp.Should().Be(68);
        target.Level.Should().Be(2);
        target.Sp.Should().Be(25);

        fixture.Run(admin, "admin_remove_exp_sp 68 25").Should().BeTrue();

        target.Exp.Should().Be(0);
        target.Level.Should().Be(1);
        target.Sp.Should().Be(0);
    }

    [Fact]
    public void The_experience_page_names_the_target()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();
        var (target, _) = fixture.Player("Trainee");
        admin.Target = target;

        fixture.Run(admin, "admin_add_exp_sp_to_character").Should().BeTrue();

        notifier.Pages.Should().ContainSingle().Which.Should().Contain("Trainee");
    }

    [Fact]
    public void The_character_pages_show_the_counts_and_change_them()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();
        var (target, targetNotifier) = fixture.Player("Trainee");
        admin.Target = target;

        fixture.Run(admin, "admin_setkarma 42").Should().BeTrue();
        fixture.Run(admin, "admin_setpk 3").Should().BeTrue();
        fixture.Run(admin, "admin_setpvp 7").Should().BeTrue();
        fixture.Run(admin, "admin_settitle The Chosen").Should().BeTrue();
        fixture.Run(admin, "admin_set_hp 50").Should().BeTrue();

        target.Karma.Should().Be(42);
        target.PkKills.Should().Be(3);
        target.PvpKills.Should().Be(7);
        target.Title.Should().Be("The Chosen");
        target.CurrentHp.Should().Be(50);
        targetNotifier.UserInfosSent.Should().BeGreaterThan(0);

        fixture.Run(admin, "admin_current_player").Should().BeTrue();
        notifier.Pages.Should().Contain(page => page.Contains("Player: Admin"));

        fixture.Run(admin, "admin_character_list").Should().BeTrue();
        notifier.Pages.Should().Contain(page => page.Contains("Trainee"));

        fixture.Run(admin, "admin_find_character Trai").Should().BeTrue();
        notifier.Pages.Should().Contain(page => page.Contains("Trainee"));
    }

    [Fact]
    public void A_buff_is_given_listed_and_removed()
    {
        var table = BuffSkillTable();
        using var fixture = AdminFixture.Create(skillTable: table);
        var (admin, notifier) = fixture.Player();
        var (target, _) = fixture.Player("Trainee");
        admin.Target = target;

        fixture.Run(admin, "admin_buff 1 1").Should().BeTrue();
        target.Effects.Effects.Should().ContainSingle();

        fixture.Run(admin, "admin_getbuffs").Should().BeTrue();
        notifier.Pages.Should().Contain(page => page.Contains("Total skill count: 1"));

        fixture.Run(admin, $"admin_stopbuff {target.ObjectId} 1").Should().BeTrue();
        target.Effects.Effects.Should().BeEmpty();

        fixture.Run(admin, "admin_getbuffs_ps").Should().BeTrue();
        target.Effects.Passives.Should().BeEmpty();
    }

    [Fact]
    public void A_skill_is_given_to_the_target_and_removed_from_it()
    {
        var table = BuffSkillTable();
        using var fixture = AdminFixture.Create(skillTable: table);
        var (admin, _) = fixture.Player();
        var (target, targetNotifier) = fixture.Player("Trainee");
        admin.Target = target;

        fixture.Run(admin, "admin_add_skill 1 1").Should().BeTrue();
        target.SkillLevel(1).Should().Be(1);

        fixture.Run(admin, "admin_remove_skill 1").Should().BeTrue();
        target.FindSkill(1).Should().BeNull();

        fixture.Run(admin, "admin_give_all_skills").Should().BeTrue();
        targetNotifier.UserInfosSent.Should().BeGreaterThan(0);
    }

    [Fact]
    public void Kick_disconnects_the_named_character_and_every_character_that_is_not_a_game_master()
    {
        using var fixture = AdminFixture.Create();
        var (admin, _) = fixture.Player();
        var (_, victimNotifier) = fixture.Player("Victim", accessLevel: 0);
        var (_, otherNotifier) = fixture.Player("Other", accessLevel: 30);

        fixture.Run(admin, "admin_kick Victim").Should().BeTrue();
        victimNotifier.Disconnects.Should().Be(1);

        fixture.Run(admin, "admin_kick_non_gm").Should().BeTrue();
        victimNotifier.Disconnects.Should().Be(2);
        otherNotifier.Disconnects.Should().Be(1, "access level 30 is not a game master");

        fixture.Run(admin, "admin_kick Nobody").Should().BeFalse();
    }

    [Fact]
    public void Gm_speed_multiplies_the_speed_and_zero_puts_it_back()
    {
        using var fixture = AdminFixture.Create();
        var (admin, _) = fixture.Player();
        var normal = admin.MoveSpeed;

        fixture.Run(admin, "admin_gmspeed 2").Should().BeTrue();

        admin.MoveSpeed.Should().BeApproximately(normal * 2, 0.001);

        fixture.Run(admin, "admin_gmspeed 0").Should().BeTrue();

        admin.MoveSpeed.Should().BeApproximately(normal, 0.001);
    }

    [Fact]
    public void Change_level_sets_a_declared_level_and_bans_with_a_negative_one()
    {
        using var fixture = AdminFixture.Create();
        var (admin, _) = fixture.Player();
        var (target, targetNotifier) = fixture.Player("Trainee");
        admin.Target = target;

        fixture.Run(admin, "admin_changelvl 30").Should().BeTrue();
        target.AccessLevel.Should().Be(30);

        fixture.Run(admin, "admin_changelvl 33").Should().BeFalse();

        fixture.Run(admin, "admin_changelvl -1").Should().BeTrue();
        target.AccessLevel.Should().Be(-1);
        targetNotifier.Disconnects.Should().Be(1);
    }

    [Fact]
    public void An_instance_is_created_entered_listed_and_destroyed()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();
        var (target, _) = fixture.Player("Trainee");

        fixture.Run(admin, "admin_createinstance pvp").Should().BeTrue();
        var instance = fixture.World.Registry.Instances.Single(candidate => candidate.Id >= 300000);
        instance.Pvp.Should().BeTrue();

        fixture.Run(admin, "admin_listinstances").Should().BeTrue();
        notifier.Messages.Should().Contain(message => message.Contains(instance.Id.ToString(CultureInfo.InvariantCulture)));

        admin.Target = target;
        fixture.Run(admin, $"admin_setinstance {instance.Id}").Should().BeTrue();
        target.InstanceId.Should().Be(instance.Id);

        fixture.Run(admin, $"admin_destroyinstance {instance.Id}").Should().BeTrue();
        target.InstanceId.Should().Be(0);
    }

    [Fact]
    public void An_announcement_reaches_every_character_and_a_gm_chat_only_the_game_masters()
    {
        using var fixture = AdminFixture.Create();
        var (admin, _) = fixture.Player();
        var (player, playerNotifier) = fixture.Player("Player", accessLevel: 0);
        var (_, gmNotifier) = fixture.Player("Helper", accessLevel: 70);

        fixture.Run(admin, "admin_announce A line").Should().BeTrue();
        playerNotifier.Messages.Should().Contain("A line");
        gmNotifier.Messages.Should().Contain("A line");

        playerNotifier.Messages.Clear();
        gmNotifier.Messages.Clear();
        fixture.Run(admin, "admin_gmchat A secret").Should().BeTrue();

        gmNotifier.Messages.Should().Contain(message => message.Contains("A secret"));
        playerNotifier.Messages.Should().BeEmpty();
        player.AccessLevel.Should().Be(0);
    }

    [Fact]
    public void The_online_and_server_pages_open_and_report_the_players()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();
        _ = fixture.Player("Trainee");

        fixture.Run(admin, "admin_online").Should().BeTrue();
        notifier.Pages.Last().Should().Contain("Online Player Report");

        fixture.Run(admin, "admin_serverinfo").Should().BeTrue();
        notifier.Pages.Last().Should().Contain("Mb");

        fixture.Run(admin, "admin_zone_check").Should().BeTrue();
        notifier.Pages.Last().Should().NotContain("%ZLIST%", "the page's fields are replaced");
    }

    [Fact]
    public void Summon_creates_an_item_for_an_id_below_the_npc_offset()
    {
        using var fixture = AdminFixture.Create();
        var (admin, _) = fixture.Player();

        fixture.Run(admin, "admin_summon 2369 2").Should().BeTrue();

        admin.Inventory.GetItemCount(2369).Should().Be(2);
    }

    [Fact]
    public void Delete_removes_the_targeted_npc_and_every_npc_in_a_radius()
    {
        using var fixture = AdminFixture.Create(Templates(), new L2.GameServer.Sandbox.SandboxConfig(new L2.GameServer.World.Location(82512, 148649, -3495)));
        var (admin, notifier) = fixture.Player();

        fixture.Run(admin, "admin_spawn 20583 2").Should().BeTrue();
        var monsters = fixture.World.Registry.Objects.OfType<Attackable>().ToList();
        admin.Target = monsters[0];

        fixture.Run(admin, "admin_delete").Should().BeTrue();
        admin.Target = monsters[1];
        fixture.Run(admin, "admin_delete").Should().BeTrue();

        fixture.World.Registry.Objects.OfType<Attackable>().Should().BeEmpty();
        notifier.Messages.Should().Contain(message => message.Contains("Deleted Test mob 20583"));
    }

    private static SkillTable BuffSkillTable()
    {
        var template = SkillFixtures.Level(
            1,
            1,
            SkillFixtures.Values(("operateType", "A2"), ("targetType", "ONE")),
            SkillFixtures.Scoped(EffectScope.General, SkillFixtures.Effect("Buff")));
        return new SkillTable(
            (id, level) => id == 1 && level == 1 ? template : null,
            TestSkills.Default,
            new DatapackEffectFactory());
    }

    private static NpcTemplates Templates()
    {
        var directory = Directory.CreateTempSubdirectory("l2-admin-delete-").FullName;
        var list = new System.Xml.Linq.XElement("list", NpcFixtures.Mob(20583).Source);
        File.WriteAllText(Path.Combine(directory, "npcs.xml"), new System.Xml.Linq.XDocument(list).ToString());
        return NpcTemplates.Load(directory, customNpcs: false);
    }
}
