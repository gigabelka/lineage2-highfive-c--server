using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.AI;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.AI;

/// <summary>
/// The intelligence of a monster, run on the world's clock. An aggressive monster attacks a character it sees after its first delay; a passive one waits
/// to be attacked; a clan answers a fight that its members have seen, once they are seven seconds old; a fight that lasts two minutes ends, and the monster
/// goes back to its spawn; a monster that has drifted too far from its spawn goes back when it has no target; a dead monster drops and its corpse decays.
/// </summary>
public sealed class AttackableAiTests
{
    /// <summary>Every region is active, as the thinking of a monster needs the region it is in to be active, and the timers that switch regions on are not run here.</summary>
    private static readonly WorldConfig AlwaysOn = new(GridsAlwaysOn: true, NeighborTurnOnTime: TimeSpan.FromSeconds(1), NeighborTurnOffTime: TimeSpan.FromSeconds(90));

    [Fact]
    public void An_aggressive_monster_attacks_a_character_it_sees_once_its_first_delay_has_passed()
    {
        var fixture = WorldFixture.Create(AlwaysOn);
        var player = Character(fixture, "Victim");
        player.CurrentHp = 1_000_000;
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Mob(20583, aggroRange: 500, aggressive: true));
        player.SpawnMe(200, 0, 0);
        monster.SpawnMe(0, 0, 0);
        monster.Ai.RollGlobalAggro();

        fixture.RunSeconds(10);

        monster.Ai.Intention.Should().Be(Intention.Attack);
        monster.Ai.Target.Should().BeSameAs(player);
        monster.Attacks.AttackEndTick.Should().BeGreaterThan(0, "the monster has struck the character");
    }

    [Fact]
    public void A_passive_monster_ignores_a_character_until_the_character_attacks_it()
    {
        var fixture = WorldFixture.Create(AlwaysOn);
        var player = Character(fixture, "Passer");
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Mob(20584, aggroRange: 500, aggressive: false));
        player.SpawnMe(200, 0, 0);
        monster.SpawnMe(0, 0, 0);
        monster.Ai.RollGlobalAggro();

        fixture.RunSeconds(10);

        monster.Ai.Intention.Should().Be(Intention.Active, "a character in the world around it wakes it, and nothing angers it");
        monster.Ai.Target.Should().BeNull();
    }

    [Fact]
    public void A_monster_hit_by_a_character_fights_it_and_the_clan_in_range_joins_once_the_members_are_seven_seconds_old()
    {
        var fixture = WorldFixture.Create(AlwaysOn);
        var player = Character(fixture, "Attacker");
        var hit = Mob(fixture, clanHelpRange: 300, clans: ["ORC"]);
        var clanMember = Mob(fixture, clanHelpRange: 300, clans: ["ORC"]);
        var otherClan = Mob(fixture, clanHelpRange: 300, clans: ["RAGNA"]);
        player.SpawnMe(50, 0, 0);
        hit.SpawnMe(0, 0, 0);
        clanMember.SpawnMe(100, 0, 0);
        otherClan.SpawnMe(120, 0, 0);
        fixture.RunSeconds(8);

        hit.ReduceCurrentHp(1, player, null);

        hit.Ai.Intention.Should().Be(Intention.Attack);
        clanMember.Ai.Intention.Should().Be(Intention.Attack, "a clan member in range answers the fight");
        clanMember.Ai.Target.Should().BeSameAs(player);
        otherClan.Ai.Target.Should().BeNull("another clan does not answer");
    }

    [Fact]
    public void A_clan_member_that_was_spawned_less_than_seven_seconds_ago_does_not_answer_the_fight()
    {
        var fixture = WorldFixture.Create(AlwaysOn);
        var player = Character(fixture, "Attacker");
        var hit = Mob(fixture, clanHelpRange: 300, clans: ["ORC"]);
        var newcomer = Mob(fixture, clanHelpRange: 300, clans: ["ORC"]);
        player.SpawnMe(50, 0, 0);
        hit.SpawnMe(0, 0, 0);
        newcomer.MarkSpawned(new Location(100, 0, 0), fixture.Registry.Clock.GameTicks);
        newcomer.SpawnMe(100, 0, 0);

        hit.ReduceCurrentHp(1, player, null);

        newcomer.Ai.Target.Should().BeNull("it is too new to answer");
    }

    [Fact]
    public void A_fight_that_lasts_two_minutes_ends_and_the_monster_goes_back_to_its_spawn()
    {
        var fixture = WorldFixture.Create(AlwaysOn);
        var player = Character(fixture, "Long");
        player.CurrentHp = 1_000_000;
        var monster = Mob(fixture);
        monster.MarkSpawned(new Location(0, 0, 0), fixture.Registry.Clock.GameTicks);
        monster.SpawnMe(0, 0, 0);
        player.SpawnMe(50, 0, 0);
        monster.ReduceCurrentHp(1, player, null);

        fixture.RunSeconds(60);
        monster.Ai.Intention.Should().Be(Intention.Attack, "the fight is not over before two minutes");

        fixture.RunSeconds(65);

        monster.Ai.Intention.Should().Be(Intention.Active);
        monster.X.Should().Be(0, "the monster has gone back to its spawn");
    }

    [Fact]
    public void A_monster_that_has_drifted_too_far_from_its_spawn_walks_back_when_it_has_no_target()
    {
        var fixture = WorldFixture.Create(AlwaysOn);
        var monster = Mob(fixture);
        monster.MarkSpawned(new Location(0, 0, 0), fixture.Registry.Clock.GameTicks);
        monster.SpawnMe(400, 0, 0);
        monster.Ai.SetIntentionActive();

        fixture.RunSeconds(8);

        monster.X.Should().BeLessThan(50, "it has walked the 400 units back to its spawn");
    }

    [Fact]
    public void A_monster_that_dies_drops_its_items_and_its_corpse_decays_after_its_time()
    {
        var fixture = WorldFixture.Create(AlwaysOn);
        var killer = Character(fixture, "Killer");
        var monster = Mob(fixture, drops: [(57, 100)]);
        var dropped = new List<DropEntry>();
        monster.Dropped += (_, entries) => dropped.AddRange(entries);
        monster.SpawnMe(0, 0, 0);
        killer.SpawnMe(10, 0, 0);

        monster.ReduceCurrentHp(monster.CurrentHp + 1, killer, null);

        monster.IsDead.Should().BeTrue();
        dropped.Should().ContainSingle(entry => entry.ItemId == 57 && entry.Count == 1, "the group gives its adena at a hundred percent");
        monster.DecayTick.Should().NotBeNull();

        fixture.RunSeconds(9);

        monster.IsSpawned.Should().BeFalse("the corpse decays after its seven seconds");
    }

    [Fact]
    public void A_monster_uses_its_offensive_skill_against_the_character_it_fights()
    {
        var skill = SkillFixtures.Level(
            4100,
            1,
            SkillFixtures.Values(("operateType", "A1"), ("targetType", "ONE"), ("castRange", "600"), ("effectPoint", "-10"), ("hitTime", "500"), ("isMagic", "0")),
            SkillFixtures.Scoped(EffectScope.General, SkillFixtures.Effect("PhysicalDamage")));
        var table = new SkillTable((id, level) => id == 4100 && level == 1 ? skill : null, TestSkills.Default, new DatapackEffectFactory());
        var fixture = WorldFixture.Create(AlwaysOn, skillTable: table);
        var player = Character(fixture, "Target");
        player.CurrentHp = 1_000_000;
        var monster = Mob(fixture, aggroRange: 500, aggressive: true, skills: [(4100, 1)]);
        player.SpawnMe(200, 0, 0);
        monster.SpawnMe(0, 0, 0);
        var used = false;
        monster.SkillUsed += _ => used = true;

        fixture.RunSeconds(120);

        used.Should().BeTrue("the chance of a skill comes up on most of the thinks of two minutes");
    }

    private static TestMonster Mob(
        WorldFixture fixture,
        int clanHelpRange = 0,
        string[]? clans = null,
        (int ItemId, double Chance)[]? drops = null,
        (int Id, int Level)[]? skills = null,
        int aggroRange = 0,
        bool aggressive = false) =>
        new(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Mob(20583, aggroRange: aggroRange, clanHelpRange: clanHelpRange, aggressive: aggressive, clans: clans, skills: skills, drops: drops));

    private static Player Character(WorldFixture fixture, string name) =>
        PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), name);
}
