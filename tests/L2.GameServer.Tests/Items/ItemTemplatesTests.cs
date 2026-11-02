using FluentAssertions;
using L2.GameServer.Items;
using Xunit;

namespace L2.GameServer.Tests.Items;

public sealed class ItemTemplatesTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("l2-items-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void An_item_is_found_in_the_file_of_its_range()
    {
        Write("00100-00199.xml", Item(150, "Armor", "Test Armor", "chest"));

        var armor = new ItemTemplates(_directory).Find(150);

        armor.Should().NotBeNull();
        (armor!.Id, armor.Name, armor.Kind, armor.BodyPart).Should().Be((150, "Test Armor", ItemKind.Armor, BodyPart.Chest));
    }

    [Fact]
    public void An_id_whose_range_has_no_file_is_not_in_the_datapack()
    {
        Write("00100-00199.xml", Item(150, "Armor", "Test Armor", "chest"));

        new ItemTemplates(_directory).Find(5000).Should().BeNull();
    }

    [Fact]
    public void A_negative_id_is_not_in_the_datapack()
    {
        new ItemTemplates(_directory).Find(-1).Should().BeNull();
    }

    [Fact]
    public void An_item_with_no_body_part_set_has_none()
    {
        Write("00000-00099.xml", Item(57, "EtcItem", "Adena", bodyPart: null));

        var adena = new ItemTemplates(_directory).Find(57);

        adena.Should().NotBeNull();
        (adena!.Id, adena.Name, adena.Kind, adena.BodyPart).Should().Be((57, "Adena", ItemKind.EtcItem, BodyPart.None));
    }

    [Fact]
    public void A_body_part_the_port_does_not_know_is_refused_and_the_message_names_the_file_and_the_part()
    {
        Write("00100-00199.xml", Item(150, "Armor", "Test Armor", "tail"));

        var act = () => new ItemTemplates(_directory).Find(150);

        act.Should().Throw<InvalidDataException>().WithMessage("*00100-00199.xml*tail*");
    }

    [Fact]
    public void An_item_type_the_port_does_not_know_is_refused()
    {
        Write("00100-00199.xml", Item(150, "Gem", "Test Gem", "none"));

        var act = () => new ItemTemplates(_directory).Find(150);

        act.Should().Throw<InvalidDataException>().WithMessage("*Gem*");
    }

    [Fact]
    public void An_item_defined_twice_in_a_file_is_refused()
    {
        Write("00100-00199.xml", Item(150, "Armor", "First", "chest") + Item(150, "Armor", "Second", "chest"));

        var act = () => new ItemTemplates(_directory).Find(150);

        act.Should().Throw<InvalidDataException>().WithMessage("*defined twice*");
    }

    [Fact]
    public void A_directory_that_does_not_exist_is_refused_at_construction()
    {
        var act = () => new ItemTemplates(Path.Combine(_directory, "missing"));

        act.Should().Throw<DirectoryNotFoundException>();
    }

    [Fact]
    public void A_graded_piece_of_armour_gets_the_enchant_hp_function_and_an_ungraded_one_does_not()
    {
        Write("00100-00199.xml",
            "<item id=\"150\" type=\"Armor\" name=\"Chest\"><set name=\"bodypart\" val=\"chest\" /><set name=\"crystal_type\" val=\"D\" /></item>\n" +
            "<item id=\"151\" type=\"Armor\" name=\"Cloth\"><set name=\"bodypart\" val=\"chest\" /></item>\n");

        var items = new ItemTemplates(_directory);

        items.Find(150)!.StatFuncs.Should().Contain(func => func.Name == "enchanthp", "the reference gives every graded piece of armour the enchant HP function");
        items.Find(151)!.StatFuncs.Should().NotContain(func => func.Name == "enchanthp", "an item without a grade gets no enchant HP");
    }

    [Fact]
    public void A_weapon_reads_the_magic_weapon_flag_and_the_skill_it_gives_at_plus_four()
    {
        Write("00100-00199.xml",
            "<item id=\"160\" type=\"Weapon\" name=\"Staff\"><set name=\"bodypart\" val=\"rhand\" /><set name=\"is_magic_weapon\" val=\"true\" />" +
            "<skills><skill id=\"3006\" level=\"1\" type=\"ON_ENCHANT_4\" /></skills></item>\n");

        var staff = new ItemTemplates(_directory).Find(160);

        staff.Should().NotBeNull();
        staff!.IsMagicWeapon.Should().BeTrue();
        staff.Enchant4SkillRef.Should().Be((3006, 1));
    }

    [Fact]
    public void An_item_reads_its_reuse_delay_and_its_shared_group()
    {
        Write("08600-08699.xml",
            "<item id=\"8622\" type=\"EtcItem\" name=\"Elixir\"><set name=\"bodypart\" val=\"none\" />" +
            "<set name=\"reuse_delay\" val=\"300000\" /><set name=\"shared_reuse_group\" val=\"1\" /></item>\n" +
            "<item id=\"8623\" type=\"EtcItem\" name=\"Plain\"><set name=\"bodypart\" val=\"none\" /></item>\n");

        var items = new ItemTemplates(_directory);

        (items.Find(8622)!.ReuseDelayMs, items.Find(8622)!.SharedReuseGroup).Should().Be((300000, 1));
        (items.Find(8623)!.ReuseDelayMs, items.Find(8623)!.SharedReuseGroup).Should().Be((0, 0), "an item without the settings has no delay and no group");
    }

    private void Write(string fileName, string items) =>
        File.WriteAllText(Path.Combine(_directory, fileName), $"<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<list>\n{items}</list>\n");

    private static string Item(int id, string type, string name, string? bodyPart)
    {
        var set = bodyPart is null ? string.Empty : $"<set name=\"bodypart\" val=\"{bodyPart}\" />";
        return $"<item id=\"{id}\" type=\"{type}\" name=\"{name}\">{set}</item>\n";
    }
}
