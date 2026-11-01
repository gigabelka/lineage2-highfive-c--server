using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Items;
using L2.GameServer.Items.Handlers;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The use of an item that gives a skill: the skill lands at once, its reuse starts and the item is spent by its default action. An item whose skill has a
/// stub effect, or whose skill the datapack does not define, is refused and not spent.
/// </summary>
public sealed class ItemSkillsHandlerTests
{
    private const int PotionItem = 1060;
    private const int HealSkill = 2031;

    private readonly ItemSkills _handler = new();

    [Fact]
    public void A_potion_lands_its_skill_and_spends_one_of_its_stack()
    {
        var (player, potion) = PlayerWith(HealSkill, HealEffect());
        player.CurrentHp = 10;

        _handler.OnItemUse(player, potion, forceUse: false).Should().BeTrue();

        player.CurrentHp.Should().BeGreaterThan(10, "the heal effect landed");
        player.Inventory.GetItemCount(PotionItem).Should().Be(1, "one potion of the two is spent");
    }

    [Fact]
    public void A_potion_whose_skill_has_a_stub_effect_is_refused_and_not_spent()
    {
        var stub = SkillFixtures.Level(999, 1, SkillFixtures.Values(("targetType", "SELF")), SkillFixtures.Scoped(EffectScope.General, SkillFixtures.Effect("SummonTrap")));
        var (player, potion) = PlayerWith(999, stub);
        player.CurrentHp = 10;

        _handler.OnItemUse(player, potion, forceUse: false).Should().BeFalse();

        player.CurrentHp.Should().Be(10, "the stub effect is refused before anything lands");
        player.Inventory.GetItemCount(PotionItem).Should().Be(2, "nothing is spent");
    }

    [Fact]
    public void An_item_whose_skill_the_datapack_lacks_is_refused()
    {
        var (player, potion) = PlayerWith(4242, skill: null);

        _handler.OnItemUse(player, potion, forceUse: false).Should().BeFalse();

        player.Inventory.GetItemCount(PotionItem).Should().Be(2);
    }

    [Fact]
    public void The_handler_is_keyed_by_the_names_the_datapack_gives_it()
    {
        _handler.Keys.Should().Contain(["ItemSkills", "ItemSkillsTemplate", "Elixir"], "the datapack names all three handlers");
    }

    private static (Player Player, ItemInstance Potion) PlayerWith(int skillId, SkillTemplate? skill)
    {
        var table = new SkillTable(
            (id, level) => skill is not null && id == skill.SkillId && level == skill.Level ? skill : null,
            TestSkills.Default,
            new DatapackEffectFactory());
        var world = WorldFixture.Create(skillTable: table);
        var potionTemplate = new ItemTemplate(
            PotionItem,
            "Lesser Healing Potion",
            ItemKind.EtcItem,
            BodyPart.None,
            Stackable: true,
            EtcType: EtcItemType.Potion,
            Handler: "ItemSkills",
            DefaultAction: ItemActionType.SkillReduce,
            ImmediateEffect: true,
            ItemSkills: [new ItemSkillRef(skillId, 1)]);
        var potion = new ItemInstance(WorldFixture.NextObjectId(), potionTemplate, 2, 0, ItemLocation.Inventory, 0);
        var player = new Player(
            world.Registry,
            CharacterRecords.Create(WorldFixture.NextObjectId(), "Drinker"),
            PlayerFixtures.FighterTemplate,
            PlayerFixtures.LevelUps,
            new PlayerInventory([potion], () => WorldFixture.NextObjectId()));
        return (player, potion);
    }

    /// <summary>The skill level of a potion that heals for a known power.</summary>
    private static SkillTemplate HealEffect()
    {
        var attributes = new StatSet();
        attributes.Set("name", "Heal");
        var parameters = new StatSet();
        parameters.Set("power", "40");
        var heal = new EffectTemplate("Heal", attributes, parameters, [], null, null, null);
        return SkillFixtures.Level(
            HealSkill,
            1,
            SkillFixtures.Values(("targetType", "SELF")),
            SkillFixtures.Scoped(EffectScope.General, heal));
    }
}
