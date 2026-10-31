using System.Xml.Linq;
using FluentAssertions;
using L2.Commons.Xml;
using Xunit;

namespace L2.Commons.Tests.Xml;

public sealed class XmlElementExtensionsTests
{
    private enum Kind
    {
        Weapon,
        Armor,
    }

    [Fact]
    public void Present_attributes_are_read_as_their_types()
    {
        var element = Element("<item id=\"150\" big=\"9000000000\" weight=\"2.5\" armour=\"true\" name=\"Test\" kind=\"Armor\" off=\"0\"/>");

        element.IntAttribute("id").Should().Be(150);
        element.LongAttribute("big").Should().Be(9_000_000_000L);
        element.DoubleAttribute("weight").Should().Be(2.5);
        element.BoolAttribute("armour").Should().BeTrue();
        element.BoolAttribute("off").Should().BeFalse();
        element.StringAttribute("name").Should().Be("Test");
        element.EnumAttribute<Kind>("kind").Should().Be(Kind.Armor);
    }

    [Fact]
    public void An_absent_attribute_takes_the_default_when_one_is_given()
    {
        var element = Element("<item/>");

        element.IntAttribute("id", 7).Should().Be(7);
        element.LongAttribute("big", 8L).Should().Be(8L);
        element.DoubleAttribute("weight", 1.5).Should().Be(1.5);
        element.BoolAttribute("armour", true).Should().BeTrue();
        element.StringAttribute("name", "none").Should().Be("none");
        element.EnumAttribute("kind", Kind.Weapon).Should().Be(Kind.Weapon);
    }

    [Fact]
    public void An_absent_attribute_without_a_default_is_refused_and_the_message_gives_the_line_and_the_element()
    {
        var element = Element("<list>\n<item name=\"x\"/></list>").Element("item")!;

        var act = () => element.IntAttribute("id");

        act.Should().Throw<InvalidDataException>().WithMessage("*line 2, element <item>: the attribute id is missing.*");
    }

    [Fact]
    public void An_element_built_in_memory_has_no_file_or_line_in_its_message()
    {
        var act = () => new XElement("item").StringAttribute("name");

        act.Should().Throw<InvalidDataException>().WithMessage("an XML document, element <item>: the attribute name is missing.");
    }

    [Fact]
    public void A_present_value_that_does_not_read_as_its_type_is_refused_even_when_a_default_is_given()
    {
        var element = Element("<item id=\"abc\" big=\"9000000000\" weight=\"heavy\" armour=\"yes\" kind=\"weapon\"/>");

        Action withDefault = () => element.IntAttribute("id", 7);
        Action overflow = () => element.IntAttribute("big");
        Action weight = () => element.DoubleAttribute("weight", 1.0);
        Action armour = () => element.BoolAttribute("armour");

        withDefault.Should().Throw<InvalidDataException>().WithMessage("*'abc'*an integer*");
        overflow.Should().Throw<InvalidDataException>().WithMessage("*'9000000000'*an integer*");
        weight.Should().Throw<InvalidDataException>().WithMessage("*'heavy'*a number*");
        armour.Should().Throw<InvalidDataException>().WithMessage("*'yes'*a boolean*");
    }

    [Fact]
    public void An_enum_value_must_name_a_member_exactly_and_a_number_is_not_a_name()
    {
        var lowerCase = Element("<item kind=\"weapon\"/>");
        var number = Element("<item kind=\"1\"/>");
        Action byName = () => lowerCase.EnumAttribute<Kind>("kind");
        Action byNumber = () => number.EnumAttribute<Kind>("kind", Kind.Weapon);

        byName.Should().Throw<InvalidDataException>().WithMessage("*'weapon'*Kind*");
        byNumber.Should().Throw<InvalidDataException>().WithMessage("*'1'*Kind*");
    }

    private static XElement Element(string xml) => XDocument.Parse(xml, LoadOptions.SetLineInfo).Root!;
}
