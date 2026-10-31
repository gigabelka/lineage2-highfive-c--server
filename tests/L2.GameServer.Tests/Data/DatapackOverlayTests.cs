using FluentAssertions;
using L2.Commons.Config;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Documents.Registries;
using L2.GameServer.Items;
using Xunit;

namespace L2.GameServer.Tests.Data;

/// <summary>The custom overlay of the datapack loaders, the enchant group merge, and the case rules of the name registries.</summary>
public sealed class DatapackOverlayTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("l2-overlay-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void A_custom_item_replaces_the_base_item_with_the_same_id()
    {
        WriteItems(Path.Combine(_directory, "00100-00199.xml"), 150, "Base Armor");
        WriteItems(Path.Combine(_directory, "custom", "00100-00199.xml"), 150, "Custom Armor");

        new ItemTemplates(_directory).Find(150)!.Name.Should().Be("Custom Armor");
    }

    [Fact]
    public void Custom_items_are_not_read_when_the_flag_is_off()
    {
        WriteItems(Path.Combine(_directory, "00100-00199.xml"), 150, "Base Armor");
        WriteItems(Path.Combine(_directory, "custom", "00100-00199.xml"), 150, "Custom Armor");

        new ItemTemplates(_directory, loadCustomItems: false).Find(150)!.Name.Should().Be("Base Armor");
    }

    [Fact]
    public void An_item_defined_twice_in_the_base_files_is_refused()
    {
        WriteItems(Path.Combine(_directory, "00100-00199.xml"), 150, "First");
        WriteItems(Path.Combine(_directory, "00200-00299.xml"), 150, "Second");

        var act = () => new ItemTemplates(_directory).Find(150);

        act.Should().Throw<InvalidDataException>().WithMessage("*item 150 is defined twice*");
    }

    [Fact]
    public void The_overlay_lets_a_custom_entry_replace_a_base_entry_and_refuses_a_repeat_among_the_custom_ones()
    {
        var baseFile = Write("base.xml", "base");
        var customA = Write("custom-a.xml", "custom-a");
        var customB = Write("custom-b.xml", "custom-b");
        IEnumerable<KeyValuePair<int, string>> Read(string file)
        {
            var value = file == baseFile ? "base" : file == customA ? "custom-a" : "custom-b";
            yield return new KeyValuePair<int, string>(1, value);
        }

        var act = () => DatapackFiles.Overlay([baseFile], [customA, customB], Read, "entry");

        act.Should().Throw<InvalidDataException>().WithMessage("*entry 1 is defined twice among the custom files*");
        DatapackFiles.Overlay([baseFile], [customA], Read, "entry")[1].Should().Be("custom-a");
    }

    [Fact]
    public void The_same_enchant_group_written_twice_adds_its_steps()
    {
        var path = Write(
            "groups.xml",
            "<?xml version=\"1.0\" encoding=\"UTF-8\"?><list>"
            + "<group id=\"1\"><enchant level=\"1\" adena=\"1\" /><enchant level=\"2\" adena=\"1\" /></group>"
            + "<group id=\"1\"><enchant level=\"3\" adena=\"1\" /></group>"
            + "<group id=\"2\"><enchant level=\"1\" adena=\"1\" /></group></list>");

        var groups = EnchantSkillGroups.Load(path);

        groups.GroupSize(1).Should().Be(3);
        groups.GroupSize(2).Should().Be(1);
        groups.GroupSize(3).Should().BeNull();
    }

    [Fact]
    public void Effect_names_match_the_reference_handler_names_case_sensitively()
    {
        EffectRegistry.Find("Buff").Should().NotBeNull();
        EffectRegistry.Find("buff").Should().BeNull("the reference's handler map is keyed by the exact class name");
    }

    [Fact]
    public void Condition_names_match_case_insensitively_within_their_element_only()
    {
        ConditionRegistry.Find(ConditionScope.Player, "SiegeZone").Should().NotBeNull("the reference lower-cases the attribute names");
        ConditionRegistry.Find(ConditionScope.Target, "level").Should().NotBeNull();
        ConditionRegistry.Find(ConditionScope.Using, "level").Should().BeNull("the using element has no level check");
    }

    [Fact]
    public void The_custom_switches_read_their_keys_and_an_absent_key_is_off()
    {
        var general = IniConfigReader.Parse("CustomItemsLoad = True\nCustomNpcData = False\n");

        DatapackOptions.From(general).Should().BeEquivalentTo(new DatapackOptions(CustomItems: true, CustomNpcs: false, CustomSkills: false));
    }

    private string Write(string name, string content)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllText(path, content);
        return path;
    }

    private static void WriteItems(string path, int id, string name)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><list><item id=\"{id}\" type=\"EtcItem\" name=\"{name}\" /></list>");
    }
}
