using System.Xml.Linq;
using System.Globalization;
using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.AI;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Items;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Summons;

/// <summary>
/// The Summon effect: a character with no summon out gets a servitor beside it, which follows it, fights what it is commanded to fight, and goes back to
/// following when the target is gone. A character that has a summon out gets no second one, and a template the datapack does not hold makes nothing.
/// </summary>
public sealed class SummonEffectTests
{
    private const int KatTheCatNpcId = 14114;
    private const int SummonKatTheCat = 1111;

    [Fact]
    public void The_effect_makes_a_servitor_beside_a_character_with_none_and_the_servitor_follows_the_character()
    {
        var fixture = WorldFixture.Create(npcs: Templates(KatTheCatNpcId, "Pet"));
        var owner = OwnerOf(fixture);
        owner.SpawnMe(1000, 2000, 0);

        KatEffect().OnStart(owner, owner, SummonSkill());

        var servitor = owner.Summon.Should().BeOfType<Servitor>().Subject;
        servitor.IsSpawned.Should().BeTrue("the servitor is in the world");
        servitor.InstanceId.Should().Be(owner.InstanceId, "it is in the instance of its owner");
        servitor.CalculateDistance2D(owner).Should().BeLessThanOrEqualTo(142, "it is placed within a hundred units each way of its owner");
        servitor.ReferenceSkillId.Should().Be(SummonKatTheCat);
        servitor.LifeTimeMs.Should().Be(1_200_000);
        servitor.Ai.Intention.Should().Be(Intention.Follow);
    }

    [Fact]
    public void A_character_that_has_a_servitor_out_gets_no_second_one()
    {
        var fixture = WorldFixture.Create(npcs: Templates(KatTheCatNpcId, "Pet"));
        var owner = OwnerOf(fixture);
        owner.SpawnMe(0, 0, 0);
        KatEffect().OnStart(owner, owner, SummonSkill());
        var first = owner.Summon;

        KatEffect().OnStart(owner, owner, SummonSkill());

        owner.Summon.Should().BeSameAs(first, "the summon is refused while one is out");
    }

    [Fact]
    public void A_template_the_datapack_lacks_and_an_effector_that_is_not_a_character_make_nothing()
    {
        var fixture = WorldFixture.Create(npcs: Templates(KatTheCatNpcId, "Pet"));
        var owner = OwnerOf(fixture);
        owner.SpawnMe(0, 0, 0);
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        monster.SpawnMe(100, 0, 0);

        new SummonEffect(Template(npcId: 99999)).OnStart(owner, owner, SummonSkill());
        KatEffect().OnStart(monster, monster, SummonSkill());

        owner.Summon.Should().BeNull();
    }

    [Fact]
    public void A_commanded_servitor_fights_its_target_and_follows_again_when_the_target_is_gone()
    {
        var fixture = WorldFixture.Create(npcs: Templates(KatTheCatNpcId, "Pet"));
        var owner = OwnerOf(fixture);
        owner.SpawnMe(0, 0, 0);
        KatEffect().OnStart(owner, owner, SummonSkill());
        var servitor = owner.Summon.Should().BeOfType<Servitor>().Subject;
        var monster = new TestMonster(fixture.Registry, WorldFixture.NextObjectId(), NpcFixtures.Template(20583));
        monster.CurrentHp = 1_000_000;
        monster.SpawnMe(300, 0, 0);

        servitor.CanAttack(monster).Should().BeTrue("a living monster in the instance is a target");
        servitor.CanAttack(owner).Should().BeFalse("the owner is never a target");
        servitor.DoSummonAttack(monster);
        servitor.Ai.Intention.Should().Be(Intention.Attack);
        servitor.Ai.Target.Should().BeSameAs(monster);

        monster.DecayMe();
        servitor.Ai.Think();

        servitor.Ai.Intention.Should().Be(Intention.Follow, "there is nothing left to fight, so it walks after its owner");
        servitor.Ai.Target.Should().BeNull();
    }

    [Fact]
    public void A_servitor_far_from_its_owner_walks_back_to_it()
    {
        var fixture = WorldFixture.Create(npcs: Templates(KatTheCatNpcId, "Pet"));
        var owner = OwnerOf(fixture);
        owner.SpawnMe(0, 0, 0);
        KatEffect().OnStart(owner, owner, SummonSkill());
        var servitor = owner.Summon.Should().BeOfType<Servitor>().Subject;
        servitor.SetXyz(600, 0, 0);

        servitor.Ai.Think();

        servitor.IsMoving.Should().BeTrue("it is further off than the follow distance, so it walks to its owner");
    }

    /// <summary>The effect of the skill's level 4: Kat the Cat, with a life time of twenty minutes and nothing taken at each interval.</summary>
    private static SummonEffect KatEffect() => new(Template(KatTheCatNpcId));

    private static EffectTemplate Template(int npcId) => HandlerFixtures.Effect(
        "Summon",
        0,
        ("npcId", npcId.ToString(CultureInfo.InvariantCulture)),
        ("lifeTime", "1200"),
        ("consumeItemId", "0"),
        ("consumeItemCount", "0"));

    private static Skill SummonSkill() => HandlerFixtures.General(SummonKatTheCat);

    private static Player OwnerOf(WorldFixture fixture) =>
        new(fixture.Registry, CharacterRecords.Create(WorldFixture.NextObjectId(), "Summoner", account: "account"), PlayerFixtures.FighterTemplate, PlayerFixtures.LevelUps, new PlayerInventory([]));

    /// <summary>The NPC templates of a datapack with one template of the given id and type, written to a temporary directory.</summary>
    private static NpcTemplates Templates(int npcId, string type)
    {
        var directory = Directory.CreateTempSubdirectory("l2-summon-npcs-").FullName;
        var list = new XElement("list", NpcFixtures.Template(npcId, level: 37, type: type).Source);
        File.WriteAllText(Path.Combine(directory, "npcs.xml"), new XDocument(list).ToString());
        return NpcTemplates.Load(directory, customNpcs: false);
    }
}
