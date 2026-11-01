using System.Xml.Linq;
using FluentAssertions;
using L2.GameServer.Administration;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Administration;

/// <summary>
/// The class master of <c>config/ClassMaster.xml</c> as the voiced commands serve it: the file's options, the class change with its level gate and its items,
/// and the noble status.
/// </summary>
public sealed class ClassMasterTests
{
    [Fact]
    public void The_file_is_read_with_its_options_items_and_noble_reward()
    {
        var data = Load(
            """
            <list>
              <classMaster classChangeEnabled="true">
                <classChangeOption name="Free">
                  <appliesTo><category>FIRST_CLASS_GROUP</category></appliesTo>
                </classChangeOption>
                <classChangeOption name="Paid">
                  <appliesTo><category>FIRST_CLASS_GROUP</category></appliesTo>
                  <conditions><item id="57" count="1000000" /></conditions>
                  <rewards><item id="2369" count="1" /><setNoble /></rewards>
                </classChangeOption>
              </classMaster>
            </list>
            """);

        data.ClassChangeEnabled.Should().BeTrue();
        data.Options.Should().HaveCount(2);
        data.Options[1].Name.Should().Be("Paid");
        data.Options[1].Conditions.Should().ContainSingle().Which.Should().Be(new ClassMasterItem(57, 1_000_000));
        data.Options[1].Rewards.Should().ContainSingle().Which.Should().Be(new ClassMasterItem(2369, 1));
        data.Options[1].SetNoble.Should().BeTrue();
        data.Options[1].SetHero.Should().BeFalse();
    }

    [Fact]
    public void A_disabled_file_offers_no_option()
    {
        var data = Load("""<list><classMaster classChangeEnabled="false"><classChangeOption name="Free"><appliesTo><category>FIRST_CLASS_GROUP</category></appliesTo></classChangeOption></classMaster></list>""");

        data.ClassChangeEnabled.Should().BeFalse();
        data.Options.Should().BeEmpty();
    }

    [Fact]
    public void A_character_of_level_twenty_changes_to_the_first_class_of_its_tree()
    {
        using var fixture = AdminFixture.Create(classMaster: FreeConfig());
        var (player, notifier) = fixture.Player();
        player.SetLevel(20);

        fixture.RunVoiced(player, ".classmaster").Should().BeTrue();
        notifier.Pages.Should().Contain(page => page.Contains("WARRIOR"));

        fixture.RunVoiced(player, ".setclass 1").Should().BeTrue();

        player.ClassId.Should().Be(1);
        player.BaseClassId.Should().Be(1);
        notifier.UserInfosSent.Should().BeGreaterThan(0);
    }

    [Fact]
    public void The_level_gate_refuses_a_character_below_it()
    {
        using var fixture = AdminFixture.Create(classMaster: FreeConfig());
        var (player, notifier) = fixture.Player();

        fixture.RunVoiced(player, ".setclass 1").Should().BeFalse();

        player.ClassId.Should().Be(0);
        notifier.Messages.Should().Contain(message => message.Contains("not open"));
    }

    [Fact]
    public void A_paid_option_takes_its_items_and_gives_its_rewards()
    {
        using var fixture = AdminFixture.Create(classMaster: PaidConfig());
        var (player, _) = fixture.Player();
        player.SetLevel(20);
        player.Inventory.AddItem(fixture.Data.Items.Find(57)!, 100);

        fixture.RunVoiced(player, ".setclass 1").Should().BeTrue();

        player.Inventory.GetItemCount(57).Should().Be(0);
        player.Inventory.GetItemCount(2369).Should().Be(1);
        player.IsNoble.Should().BeTrue();
        player.ClassId.Should().Be(1);
    }

    [Fact]
    public void A_paid_option_is_refused_without_its_items()
    {
        using var fixture = AdminFixture.Create(classMaster: PaidConfig());
        var (player, notifier) = fixture.Player();
        player.SetLevel(20);

        fixture.RunVoiced(player, ".setclass 1").Should().BeFalse();

        player.ClassId.Should().Be(0);
        notifier.Messages.Should().Contain(message => message.Contains("do not have enough"));
    }

    [Fact]
    public void Noblesse_waits_for_level_twenty_five()
    {
        using var fixture = AdminFixture.Create();
        var (player, _) = fixture.Player();

        fixture.RunVoiced(player, ".noblesse").Should().BeFalse();
        player.IsNoble.Should().BeFalse();

        player.SetLevel(75);
        fixture.RunVoiced(player, ".noblesse").Should().BeTrue();
        player.IsNoble.Should().BeTrue();
    }

    /// <summary>The item 57 (Adena) the paid option costs, added to the test datapack's items in the fixture of the file.</summary>
    private static ClassMasterData FreeConfig() => Load(
        """
        <list>
          <classMaster classChangeEnabled="true">
            <classChangeOption name="Free">
              <appliesTo><category>FIRST_CLASS_GROUP</category></appliesTo>
            </classChangeOption>
          </classMaster>
        </list>
        """);

    private static ClassMasterData PaidConfig() => Load(
        """
        <list>
          <classMaster classChangeEnabled="true">
            <classChangeOption name="Paid">
              <appliesTo><category>FIRST_CLASS_GROUP</category></appliesTo>
              <conditions><item id="57" count="100" /></conditions>
              <rewards><item id="2369" count="1" /><setNoble /></rewards>
            </classChangeOption>
          </classMaster>
        </list>
        """);

    /// <summary>Loads the class master from a temporary file, in a directory with nothing else.</summary>
    private static ClassMasterData Load(string xml)
    {
        var directory = Directory.CreateTempSubdirectory("l2-class-master-").FullName;
        File.WriteAllText(Path.Combine(directory, "ClassMaster.xml"), XDocument.Parse(xml).ToString());
        return ClassMasterData.Load(directory);
    }
}
