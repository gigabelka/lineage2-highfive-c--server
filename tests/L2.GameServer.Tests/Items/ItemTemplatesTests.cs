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

    private void Write(string fileName, string items) =>
        File.WriteAllText(Path.Combine(_directory, fileName), $"<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n<list>\n{items}</list>\n");

    private static string Item(int id, string type, string name, string? bodyPart)
    {
        var set = bodyPart is null ? string.Empty : $"<set name=\"bodypart\" val=\"{bodyPart}\" />";
        return $"<item id=\"{id}\" type=\"{type}\" name=\"{name}\">{set}</item>\n";
    }
}
