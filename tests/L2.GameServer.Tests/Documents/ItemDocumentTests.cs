using FluentAssertions;
using L2.GameServer.Documents;
using L2.GameServer.Items;
using Xunit;

namespace L2.GameServer.Tests.Documents;

/// <summary>The item reader on small files: the enchant funcs of each kind of item, the stat funcs, the item skills, the capsules and the conditions.</summary>
public sealed class ItemDocumentTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("l2-items-doc-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void A_shield_gets_a_shield_defence_enchant()
    {
        var item = Read(Item(150, "Armor", "lhand", "<stats />")).Single();

        item.Funcs.Should().ContainSingle(func => func.Name == "enchant" && func.Stat == "sDef");
    }

    [Fact]
    public void An_accessory_gets_a_magic_defence_enchant()
    {
        var item = Read(Item(151, "Armor", "neck", "<stats />")).Single();

        item.Funcs.Should().ContainSingle(func => func.Name == "enchant" && func.Stat == "mDef");
    }

    [Fact]
    public void A_body_armour_gets_a_power_defence_enchant()
    {
        var item = Read(Item(152, "Armor", "chest", "<stats />")).Single();

        item.Funcs.Should().ContainSingle(func => func.Name == "enchant" && func.Stat == "pDef");
    }

    [Fact]
    public void A_weapon_gets_enchants_on_its_attack_and_magic_attack()
    {
        var item = Read(Item(153, "Weapon", "rhand", "<stats />")).Single();

        item.Funcs.Where(func => func.Name == "enchant").Select(func => func.Stat).Should().BeEquivalentTo("pAtk", "mAtk");
    }

    [Fact]
    public void Stat_elements_set_add_or_multiply_by_their_stat_name()
    {
        const string stats = "<stats><stat type=\"pAtk\">10</stat><stat type=\"accCombat\">3</stat><stat type=\"magicSuccRes\">5</stat></stats>";
        var item = Read(Item(154, "Weapon", "rhand", stats)).Single();

        item.Funcs.Where(func => func.Name != "enchant").Should().BeEquivalentTo(
            new[]
            {
                new FuncTemplate("set", "pAtk", 0, 10, null, null),
                new FuncTemplate("add", "accCombat", 0, 3, null, null),
                new FuncTemplate("mul", "magicSuccRes", 0, 5, null, null),
            },
            options => options.WithStrictOrdering());
    }

    [Fact]
    public void Item_skills_are_written_under_the_key_of_their_type()
    {
        const string skills = "<skills><skill id=\"1\" level=\"1\" /><skill id=\"2\" level=\"1\" />"
            + "<skill id=\"3\" level=\"2\" type=\"ON_CRITICAL_SKILL\" type_chance=\"25\" /></skills>";
        var item = Read(Item(155, "EtcItem", "none", skills)).Single();

        item.Set.GetString("item_skill").Should().Be("1-1;2-1");
        item.Set.GetString("oncrit_skill").Should().Be("3-2");
        item.Set.GetString("oncrit_chance").Should().Be("25");
    }

    [Fact]
    public void A_capsule_gives_its_items_with_their_count_range_and_chance()
    {
        const string capsule = "<capsuled_items><item id=\"57\" min=\"10\" max=\"20\" chance=\"50\" /></capsuled_items>";
        var item = Read(Item(156, "EtcItem", "none", capsule)).Single();

        item.CapsuledItems.Should().BeEquivalentTo(new[] { new ExtractableProduct(57, 10, 20, 50, 0, 0) });
    }

    [Fact]
    public void A_condition_block_keeps_its_message_id_and_the_add_name_flag()
    {
        const string conditions = "<conditions msgId=\"113\" addName=\"1\"><player flyMounted=\"false\" /></conditions>";
        var item = Read(Item(157, "EtcItem", "none", conditions)).Single();

        var block = item.Conditions.Single();
        block.MessageId.Should().Be(113);
        block.AddName.Should().BeTrue();
    }

    [Fact]
    public void A_table_in_an_item_set_takes_the_first_level()
    {
        var item = Read(Item(158, "EtcItem", "none", "<table name=\"#x\">5</table><set name=\"x\" val=\"#x\" />")).Single();

        item.Set.GetString("x").Should().Be("5");
    }

    [Fact]
    public void A_table_in_an_item_condition_is_refused_because_no_level_applies()
    {
        const string conditions = "<table name=\"#x\">5</table><conditions><player level=\"#x\" /></conditions>";

        var act = () => Read(Item(159, "EtcItem", "none", conditions));

        act.Should().Throw<InvalidDataException>().WithMessage("*#x*no level applies*");
    }

    [Fact]
    public void An_item_type_the_port_does_not_know_is_refused()
    {
        var act = () => Read(Item(160, "Gem", "none", string.Empty));

        act.Should().Throw<InvalidDataException>().WithMessage("*Gem*");
    }

    [Fact]
    public void A_skill_type_the_port_does_not_know_is_refused()
    {
        var act = () => Read(Item(161, "EtcItem", "none", "<skills><skill id=\"1\" level=\"1\" type=\"ON_SOMETHING\" /></skills>"));

        act.Should().Throw<InvalidDataException>().WithMessage("*ON_SOMETHING*");
    }

    private IReadOnlyList<ItemDefinition> Read(string xml)
    {
        var path = Path.Combine(_directory, $"{Guid.NewGuid():N}.xml");
        File.WriteAllText(path, xml);
        return new ItemDocument(path).Read();
    }

    /// <summary>One item with its body part and its body, in a file of one list.</summary>
    private static string Item(int id, string type, string bodyPart, string body) =>
        $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><list><item id=\"{id}\" type=\"{type}\" name=\"Test {id}\">"
        + $"<set name=\"bodypart\" val=\"{bodyPart}\" />{body}</item></list>";
}
