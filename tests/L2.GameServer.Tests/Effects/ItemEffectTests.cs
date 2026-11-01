using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Items;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Effects;

/// <summary>
/// The two restorations: <c>Restoration</c> gives one item of a fixed count, and <c>RestorationRandom</c> rolls its groups and gives the items of the group
/// the roll falls in. The items come from the datapack's templates, so the world is given them.
/// </summary>
public sealed class ItemEffectTests
{
    private const int Soulshot = 1463;

    private static readonly Lazy<GameData> Datapack = new(() => GameData.Load(RepositoryPaths.DatapackRoot));

    private readonly WorldFixture _fixture = WorldFixture.Create(items: Datapack.Value.Items);

    [Fact]
    public void A_restoration_gives_its_count_of_the_item()
    {
        var player = Player();
        var effect = new Restoration(Template("Restoration", count: 300));

        effect.OnStart(player, player, SkillFixtures.Make(SkillFixtures.Level(1)));

        player.Inventory.GetItemCount(Soulshot).Should().Be(300);
    }

    [Fact]
    public void A_restoration_of_an_item_the_datapack_lacks_gives_nothing()
    {
        var player = Player();
        var effect = new Restoration(Template("Restoration", count: 5, itemId: 999_999));

        effect.OnStart(player, player, SkillFixtures.Make(SkillFixtures.Level(1)));

        player.Inventory.Items.Should().BeEmpty();
    }

    [Fact]
    public void A_restoration_random_gives_the_items_of_the_group_the_roll_falls_in()
    {
        var player = Player();
        var groups = new RestorationGroup[]
        {
            new(0f, [new RestorationItem(1, 1, 0, 0)]),
            new(100f, [new RestorationItem(Soulshot, 50, 0, 0)]),
        };
        var effect = new RestorationRandom(Template("RestorationRandom", count: 0, groups: groups));

        effect.OnStart(player, player, SkillFixtures.Make(SkillFixtures.Level(1)));

        player.Inventory.GetItemCount(Soulshot).Should().Be(50, "the only group with a chance is the second");
    }

    [Fact]
    public void A_restoration_random_of_no_groups_sends_nothing_found()
    {
        var player = Player();
        var notifier = new RecordingNotifier();
        player.Notifier = notifier;
        var effect = new RestorationRandom(Template("RestorationRandom", count: 0, groups: []));

        effect.OnStart(player, player, SkillFixtures.Make(SkillFixtures.Level(1)));

        notifier.Messages.Should().Contain(RestorationRandom.NothingFoundMessage);
    }

    private Player Player() =>
        new(
            _fixture.Registry,
            CharacterRecords.Create(WorldFixture.NextObjectId(), "Restorer"),
            PlayerFixtures.FighterTemplate,
            PlayerFixtures.LevelUps,
            new PlayerInventory([], () => WorldFixture.NextObjectId()));

    private static EffectTemplate Template(string name, long count, int itemId = Soulshot, IReadOnlyList<RestorationGroup>? groups = null)
    {
        var attributes = new StatSet();
        attributes.Set("name", name);
        var parameters = new StatSet();
        parameters.Set("itemId", itemId.ToString(System.Globalization.CultureInfo.InvariantCulture));
        parameters.Set("itemCount", count.ToString(System.Globalization.CultureInfo.InvariantCulture));
        return new EffectTemplate(name, attributes, parameters, [], null, null, groups);
    }
}
