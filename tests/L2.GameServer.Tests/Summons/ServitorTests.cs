using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Summons;
using L2.GameServer.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace L2.GameServer.Tests.Summons;

/// <summary>
/// A servitor on its own: it is made from its template with its vitals full and its time at the start, its time runs out, it takes its item from the owner
/// at each interval, and a dead one leaves the world when its corpse decays.
/// </summary>
public sealed class ServitorTests
{
    /// <summary>Kat the Cat's template, which is a pet-type template of the datapack, and the skill that summons it.</summary>
    private const int KatTheCatNpcId = 14114;
    private const int SummonKatTheCat = 1111;
    private const int LifeTimeMs = 1_200_000;

    /// <summary>A stackable etc item of the test datapack, which stands in for the reagent of a servitor.</summary>
    private const int Reagent = 5588;

    [Fact]
    public void A_servitor_is_made_from_its_template_with_its_vitals_full_and_its_time_at_the_start()
    {
        var fixture = WorldFixture.Create();
        var owner = OwnerWith(fixture);

        var servitor = MakeServitor(fixture, owner);

        servitor.IsServitor.Should().BeTrue();
        servitor.Level.Should().Be(37, "a servitor is the level of its template");
        servitor.CurrentHp.Should().Be(servitor.MaxHp);
        servitor.CurrentMp.Should().Be(servitor.MaxMp);
        servitor.LifeTimeMs.Should().Be(LifeTimeMs);
        servitor.LifeTimeRemainingMs.Should().Be(LifeTimeMs);
        servitor.ReferenceSkillId.Should().Be(SummonKatTheCat);
        servitor.Owner.Should().BeSameAs(owner);
    }

    [Fact]
    public void Its_time_runs_down_and_it_leaves_when_the_time_has_run_out()
    {
        var fixture = WorldFixture.Create();
        var servitor = MakeServitor(fixture, OwnerWith(fixture));

        servitor.Age(LifeTimeMs - 1).Should().BeTrue("there is a millisecond left");
        servitor.LifeTimeRemainingMs.Should().Be(1);
        servitor.Age(2).Should().BeFalse("the time has run out, and the servitor must leave");
    }

    [Fact]
    public void It_takes_its_item_from_the_owner_at_each_interval_and_leaves_when_the_owner_has_none_left()
    {
        var fixture = WorldFixture.Create();
        var owner = OwnerWith(fixture, new ItemInstance(WorldFixture.NextObjectId(), TestDatapack.Shared.Items.Find(Reagent)!, 2, 0, ItemLocation.Inventory, 0));
        var servitor = MakeServitor(fixture, owner);
        servitor.SetItemConsumption(Reagent, 1, intervalMs: 1000);

        servitor.Age(999).Should().BeTrue("the first interval is not over");
        owner.Inventory.GetItemCount(Reagent).Should().Be(2);

        servitor.Age(1).Should().BeTrue("the interval is over, and one item is taken");
        owner.Inventory.GetItemCount(Reagent).Should().Be(1);

        servitor.Age(1000).Should().BeTrue("the second interval takes the last item");
        owner.Inventory.GetItemCount(Reagent).Should().Be(0);

        servitor.Age(1000).Should().BeFalse("the owner has nothing for the next interval, so the servitor leaves");
    }

    [Fact]
    public void A_servitor_that_takes_nothing_stays_as_long_as_its_time_does()
    {
        var fixture = WorldFixture.Create();
        var servitor = MakeServitor(fixture, OwnerWith(fixture));

        servitor.Age(LifeTimeMs / 2).Should().BeTrue();
        servitor.Age(LifeTimeMs / 2 - 1).Should().BeTrue("no item is asked for, so the time alone decides");
    }

    [Fact]
    public void A_dead_servitor_leaves_the_world_and_its_owner_has_no_summon_when_its_corpse_has_decayed()
    {
        var fixture = WorldFixture.Create();
        var owner = OwnerWith(fixture);
        owner.SpawnMe(0, 0, 0);
        var servitor = MakeServitor(fixture, owner);
        owner.Summon = servitor;
        servitor.SpawnMe(10, 0, 0);

        servitor.Die();

        servitor.DecayTick.Should().NotBeNull("the corpse decays after its time");
        var tasks = new SummonTaskManager(fixture.Scheduler, fixture.Registry, NullLogger<SummonTaskManager>.Instance);
        tasks.Tick();
        servitor.IsSpawned.Should().BeTrue("the corpse is still there before its time");

        fixture.RunSeconds(fixture.Registry.AiSettings.CorpseSeconds + 1);
        tasks.Tick();

        servitor.IsSpawned.Should().BeFalse();
        owner.Summon.Should().BeNull("the owner may summon again");
    }

    [Fact]
    public void The_task_takes_a_servitor_out_when_its_owner_has_no_item_for_its_interval()
    {
        var fixture = WorldFixture.Create();
        var owner = OwnerWith(fixture);
        owner.SpawnMe(0, 0, 0);
        var servitor = MakeServitor(fixture, owner);
        servitor.SetItemConsumption(Reagent, 1, intervalMs: 100);
        owner.Summon = servitor;
        servitor.SpawnMe(10, 0, 0);
        var tasks = new SummonTaskManager(fixture.Scheduler, fixture.Registry, NullLogger<SummonTaskManager>.Instance);

        fixture.RunSeconds(1);
        tasks.Tick();

        servitor.IsSpawned.Should().BeFalse("the first interval found no item");
        owner.Summon.Should().BeNull();
    }

    private static Servitor MakeServitor(WorldFixture fixture, Player owner)
    {
        var template = NpcFixtures.Template(KatTheCatNpcId, level: 37, type: "Pet");
        return new Servitor(fixture.Registry, WorldFixture.NextObjectId(), template, owner, SummonKatTheCat, LifeTimeMs);
    }

    /// <summary>A character with the given items and no client, built like the test characters of the other tests but with its own inventory.</summary>
    private static Player OwnerWith(WorldFixture fixture, params ItemInstance[] items) =>
        new(fixture.Registry, CharacterRecords.Create(WorldFixture.NextObjectId(), "Owner", account: "account"), PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory(items));
}
