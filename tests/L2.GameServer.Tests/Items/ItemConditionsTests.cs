using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The conditions of an item template, which the client's use of a carried item checks. The checks are the datapack's <c>player</c> checks; the state the
/// port does not have answers as the reference answers for an absent feature.
/// </summary>
public sealed class ItemConditionsTests
{
    private static readonly Lazy<CategoryData> Categories = new(() =>
        CategoryData.Load(Path.Combine(RepositoryPaths.DatapackRoot, "data", "CategoryData.xml")));

    private readonly WorldFixture _fixture = WorldFixture.Create(categories: Categories.Value);

    [Fact]
    public void The_race_check_holds_for_a_named_race_only()
    {
        var player = Player();

        ItemConditions.Check(Item(Condition(ConditionScope.Player, "races", "HUMAN")), player).Should().BeTrue();
        ItemConditions.Check(Item(Condition(ConditionScope.Player, "races", "ELF,DARK_ELF")), player).Should().BeFalse();
    }

    [Fact]
    public void The_level_and_its_range_are_checked()
    {
        var player = Player(level: 20);

        ItemConditions.Check(Item(Condition(ConditionScope.Player, "level", "20")), player).Should().BeTrue();
        ItemConditions.Check(Item(Condition(ConditionScope.Player, "level", "21")), player).Should().BeFalse();
        ItemConditions.Check(Item(Condition(ConditionScope.Player, "levelrange", "10;30")), player).Should().BeTrue();
        ItemConditions.Check(Item(Condition(ConditionScope.Player, "levelrange", "21;30")), player).Should().BeFalse();
    }

    [Fact]
    public void The_sex_is_read_from_the_character()
    {
        var player = Player();

        ItemConditions.Check(Item(Condition(ConditionScope.Player, "sex", "0")), player).Should().BeTrue("the fixture is male");
        ItemConditions.Check(Item(Condition(ConditionScope.Player, "sex", "1")), player).Should().BeFalse();
    }

    [Fact]
    public void The_state_the_port_lacks_answers_as_the_reference_answers_without_it()
    {
        var player = Player();

        ItemConditions.Check(Item(Condition(ConditionScope.Player, "flymounted", "false")), player).Should().BeTrue("nothing flies");
        ItemConditions.Check(Item(Condition(ConditionScope.Player, "flymounted", "true")), player).Should().BeFalse();
        ItemConditions.Check(Item(Condition(ConditionScope.Player, "ishero", "false")), player).Should().BeTrue("there is no hero system");
        ItemConditions.Check(Item(Condition(ConditionScope.Player, "chaotic", "false")), player).Should().BeTrue("the karma is zero");
        ItemConditions.Check(Item(Condition(ConditionScope.Player, "pkcount", "0")), player).Should().BeTrue();
        ItemConditions.Check(Item(Condition(ConditionScope.Player, "castle", "0")), player).Should().BeTrue("the character has no clan and no castle");
        ItemConditions.Check(Item(Condition(ConditionScope.Player, "castle", "1")), player).Should().BeFalse();
    }

    [Fact]
    public void The_cloak_check_reads_the_flag_the_effects_set()
    {
        var player = Player();
        ItemConditions.Check(Item(Condition(ConditionScope.Player, "cloakstatus", "false")), player).Should().BeTrue();

        player.CloakSlotEnabled = true;

        ItemConditions.Check(Item(Condition(ConditionScope.Player, "cloakstatus", "false")), player).Should().BeFalse();
        ItemConditions.Check(Item(Condition(ConditionScope.Player, "cloakstatus", "true")), player).Should().BeTrue();
    }

    [Fact]
    public void The_category_check_reads_the_class_the_category_holds()
    {
        var player = Player(classId: 0);

        ItemConditions.Check(Item(Condition(ConditionScope.Player, "categorytype", "FIGHTER_GROUP")), player).Should().BeTrue();
        ItemConditions.Check(Item(Condition(ConditionScope.Player, "categorytype", "MAGE_GROUP")), player).Should().BeFalse();
    }

    [Fact]
    public void The_class_restriction_lists_the_classes_it_allows()
    {
        var player = Player(classId: 0);

        ItemConditions.Check(Item(Condition(ConditionScope.Player, "class_id_restriction", "0,10")), player).Should().BeTrue();
        ItemConditions.Check(Item(Condition(ConditionScope.Player, "class_id_restriction", "3,4")), player).Should().BeFalse();
    }

    [Fact]
    public void The_inventory_size_check_counts_the_places_under_the_limit()
    {
        var player = Player();

        ItemConditions.Check(Item(Condition(ConditionScope.Player, "invsize", "10")), player).Should().BeTrue("an empty inventory has room for ten places");
    }

    [Fact]
    public void A_check_the_port_does_not_evaluate_throws()
    {
        var act = () => ItemConditions.Check(Item(Condition(ConditionScope.Player, "checkabnormal", "STUN")), Player());

        act.Should().Throw<NotSupportedException>().WithMessage("*checkabnormal*");
    }

    private Player Player(int level = 1, int classId = 0) =>
        new(
            _fixture.Registry,
            CharacterRecords.Create(WorldFixture.NextObjectId(), "Wearer", classId: classId, level: level),
            PlayerFixtures.FighterTemplate,
            PlayerFixtures.LevelUps,
            new PlayerInventory([], () => WorldFixture.NextObjectId()));

    private static ConditionCheck Condition(ConditionScope scope, string name, string value) => new(scope, name, value);

    private static ItemTemplate Item(ConditionCheck check) => new(
        9000,
        "Conditioned",
        ItemKind.EtcItem,
        BodyPart.None,
        Conditions: [new ConditionBlock(check, Message: null, MessageId: null, AddName: false)]);
}
