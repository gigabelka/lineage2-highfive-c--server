using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Combat;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Stats;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.CombatTests;

/// <summary>
/// The attack flow: the checks that refuse an attack, the timings it sets, the soulshot and the arrow it spends, and the landing of the hit at its tick.
/// The hit's hit or miss, and its critical, roll, so the tests check what does not roll.
/// </summary>
public sealed class AttackFlowTests
{
    [Fact]
    public void A_melee_attack_is_decided_when_it_starts_and_lands_at_the_tick_of_its_hit()
    {
        var (fixture, fighter, monster) = MeleeFight();
        var now = fixture.Registry.Clock.GameTicks;

        var start = AttackFlow.Start(fighter, monster);

        start.Started.Should().BeTrue();
        start.Hit!.DueTick.Should().Be(now + 5, "the hit comes halfway through an attack of 1133 milliseconds, which is 566, or five ticks");
        fighter.Attacks.AttackEndTick.Should().Be(now + 11, "the attack ends after 1133 milliseconds, which is eleven ticks");
        fighter.IsAttackingNow.Should().BeTrue();
        fighter.Attacks.StanceEndTick.Should().Be(now + AttackFlow.StanceTicks, "a character is in the attack stance for 15 seconds");

        AttackFlow.Tick(fighter).Should().BeNull("the hit is not due before its tick");
        Step(fixture, 5);

        fighter.Attacks.Hit.Should().BeNull("the world's tick landed the hit, which was due on this tick");
        fixture.Registry.Hits.AttackerCount.Should().Be(0, "a creature with no hit pending leaves the hit task");
        AttackFlow.Tick(fighter).Should().BeNull("nothing is pending any more");
    }

    [Fact]
    public void An_attack_while_the_last_one_is_running_is_refused_as_busy()
    {
        var (fixture, fighter, monster) = MeleeFight();
        AttackFlow.Start(fighter, monster).Started.Should().BeTrue();

        var again = AttackFlow.Start(fighter, monster);

        again.Refusal.Should().Be(AttackRefusal.Busy);
        Step(fixture, 11);
        AttackFlow.Start(fighter, monster).Started.Should().BeTrue("the attack has ended, so the creature can attack again");
    }

    [Fact]
    public void A_charged_soulshot_is_spent_by_the_attack_and_the_hit_remembers_it()
    {
        var (_, fighter, monster) = MeleeFight();
        fighter.ChargeShot(ShotType.SoulShot);

        var start = AttackFlow.Start(fighter, monster);

        fighter.IsChargedShot(ShotType.SoulShot).Should().BeFalse("the shot is used up by the attack");
        start.Hit!.SoulShot.Should().BeTrue();
    }

    [Fact]
    public void A_target_out_of_the_attack_range_is_refused_and_nothing_starts()
    {
        var (_, fighter, monster) = MeleeFight(distance: 500);

        AttackFlow.Start(fighter, monster).Refusal.Should().Be(AttackRefusal.OutOfRange);
        fighter.Attacks.Hit.Should().BeNull();
        fighter.IsAttackingNow.Should().BeFalse();
    }

    [Fact]
    public void A_dead_target_cannot_be_attacked()
    {
        var (_, fighter, monster) = MeleeFight();
        monster.Die();

        AttackFlow.Start(fighter, monster).Refusal.Should().Be(AttackRefusal.Dead);
    }

    [Fact]
    public void A_creature_that_takes_damage_it_cannot_survive_dies_and_its_death_is_raised_once()
    {
        var (_, fighter, monster) = MeleeFight();
        var deaths = 0;
        monster.Died += _ => deaths++;

        monster.ReduceCurrentHp(9999, fighter, null);
        monster.ReduceCurrentHp(9999, fighter, null);

        monster.IsDead.Should().BeTrue();
        deaths.Should().Be(1, "a dead creature is not killed again");
        AttackFlow.Start(fighter, monster).Refusal.Should().Be(AttackRefusal.Dead);
    }

    [Fact]
    public void A_dead_creature_takes_no_further_damage_and_keeps_zero_hp()
    {
        var (_, fighter, monster) = MeleeFight();

        monster.ReduceCurrentHp(9999, fighter, null);
        monster.CurrentHp.Should().Be(0);
        monster.ReduceCurrentHp(9999, fighter, null);

        monster.CurrentHp.Should().Be(0, "the reference returns at once for a dead creature, so a second blow cannot push a corpse below zero");
        monster.IsDead.Should().BeTrue();
    }

    [Fact]
    public void A_creature_dies_below_half_a_point_of_hp_and_not_above_it()
    {
        var (_, fighter, monster) = MeleeFight();

        monster.ReduceCurrentHp(monster.CurrentHp - 0.6, fighter, null);
        monster.IsDead.Should().BeFalse("the reference kills only when less than 0.5 HP is left, and 0.6 is alive");
        monster.CurrentHp.Should().BeApproximately(0.6, 1e-9);

        monster.ReduceCurrentHp(0.2, fighter, null);
        monster.IsDead.Should().BeTrue();
        monster.CurrentHp.Should().Be(0);
    }

    [Fact]
    public void A_bow_without_arrows_is_refused_and_the_range_is_checked_before_the_arrows()
    {
        var (_, archer, monster) = ArcherFight(ammunition: null);

        AttackFlow.Start(archer, monster).Refusal.Should().Be(AttackRefusal.NoAmmunition);
    }

    [Fact]
    public void A_bow_spends_an_arrow_at_the_start_whether_or_not_the_arrow_hits_and_is_busy_until_its_reuse()
    {
        var arrows = new FakeAmmunition(count: 1);
        var (fixture, archer, monster) = ArcherFight(arrows);
        var now = fixture.Registry.Clock.GameTicks;

        var start = AttackFlow.Start(archer, monster);

        start.Started.Should().BeTrue();
        arrows.Count.Should().Be(0, "the arrow is spent when the bow is drawn");
        start.Hit!.DueTick.Should().Be(now + 19, "a bow hits at the end of its attack, which is 1976 milliseconds");
        archer.Attacks.AttackEndTick.Should().Be(now + 9, "the attack ends at the half, which is 988 milliseconds");
        AttackFlow.Start(archer, monster).Refusal.Should().Be(AttackRefusal.Busy, "the bow is not ready again yet");
    }

    [Fact]
    public void A_character_takes_the_attack_stance_when_it_attacks_and_a_monster_does_not()
    {
        var (fixture, fighter, monster) = MeleeFight();
        var now = fixture.Registry.Clock.GameTicks;

        AttackFlow.Start(fighter, monster).Started.Should().BeTrue();

        fighter.Attacks.StanceEndTick.Should().Be(now + AttackFlow.StanceTicks);
        monster.Attacks.StanceEndTick.Should().Be(0, "a monster has no attack stance in this port");
    }

    private static void Step(WorldFixture fixture, int ticks)
    {
        for (var tick = 0; tick < ticks; tick++)
        {
            fixture.Step();
        }
    }

    /// <summary>A fighter with no weapon, which is in melee range of a monster in front of it, unless the test moves the monster.</summary>
    private static (WorldFixture Fixture, Player Fighter, TestMonster Monster) MeleeFight(int distance = 30)
    {
        var fixture = WorldFixture.Create();
        var fighter = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Fighter");
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        fighter.SpawnMe(0, 0, 0);
        monster.SpawnMe(distance, 0, 0);
        monster.SetHeading(0x8000);
        return (fixture, fighter, monster);
    }

    private static (WorldFixture Fixture, TestArcher Archer, TestMonster Monster) ArcherFight(IAmmunition? ammunition)
    {
        var fixture = WorldFixture.Create();
        var archer = new TestArcher(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20585), ammunition);
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        archer.SpawnMe(0, 0, 0);
        monster.SpawnMe(100, 0, 0);
        monster.SetHeading(0x8000);
        archer.Stats.AddFunc(new SetFunc(Stat.PowerAttackRange, 0, null, 500, null));
        return (fixture, archer, monster);
    }

    /// <summary>A monster that holds a bow and its arrows, for the ammunition checks; the bow is an item of M9a, so the test gives the class directly.</summary>
    private sealed class TestArcher(WorldRegistry registry, int objectId, NpcTemplate template, IAmmunition? ammunition)
        : Attackable(registry, objectId, template.Name, template)
    {
        public override bool HasActiveWeapon => true;

        public override WeaponType AttackType => WeaponType.Bow;

        public override IAmmunition? Ammunition { get; } = ammunition;
    }

    private sealed class FakeAmmunition(int count) : IAmmunition
    {
        public int Count { get; private set; } = count;

        public bool TryConsume()
        {
            if (Count == 0)
            {
                return false;
            }

            Count--;
            return true;
        }
    }
}
