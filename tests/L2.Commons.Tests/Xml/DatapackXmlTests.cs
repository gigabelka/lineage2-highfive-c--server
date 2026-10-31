using System.Xml;
using FluentAssertions;
using L2.Commons.Xml;
using Xunit;

namespace L2.Commons.Tests.Xml;

public sealed class DatapackXmlTests : IDisposable
{
    private const string ListSchema = """
        <?xml version="1.0" encoding="UTF-8"?>
        <xs:schema xmlns:xs="http://www.w3.org/2001/XMLSchema" elementFormDefault="qualified">
          <xs:element name="list">
            <xs:complexType>
              <xs:sequence>
                <xs:element name="item" minOccurs="0" maxOccurs="unbounded">
                  <xs:complexType>
                    <xs:attribute name="id" type="xs:unsignedShort" use="required"/>
                  </xs:complexType>
                </xs:element>
              </xs:sequence>
            </xs:complexType>
          </xs:element>
        </xs:schema>
        """;

    private const string SchemaHint = "xmlns:xsi=\"http://www.w3.org/2001/XMLSchema-instance\" xsi:noNamespaceSchemaLocation=\"";

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "l2-datapack-xml-" + Guid.NewGuid());

    public DatapackXmlTests()
    {
        Directory.CreateDirectory(_directory);
        File.WriteAllText(Path.Combine(_directory, "list.xsd"), ListSchema);
    }

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void A_file_that_matches_the_schema_it_names_loads()
    {
        var path = Write("valid.xml", $"<list {SchemaHint}list.xsd\"><item id=\"150\"/></list>");

        var document = DatapackXml.Load(path);

        document.Root!.Elements("item").Should().ContainSingle().Which.Attribute("id")!.Value.Should().Be("150");
    }

    [Fact]
    public void A_file_that_breaks_the_schema_it_names_is_refused_and_the_message_gives_the_line()
    {
        var path = Write("broken.xml", $"<list {SchemaHint}list.xsd\">\n  <item id=\"70000\"/>\n</list>");

        var act = () => DatapackXml.Load(path);

        act.Should().Throw<InvalidDataException>()
            .WithMessage($"{path} does not match*line 2, column*");
    }

    [Fact]
    public void The_schema_is_resolved_next_to_the_file_and_is_applied_there()
    {
        Directory.CreateDirectory(Path.Combine(_directory, "nested"));
        var broken = Write(Path.Combine("nested", "broken.xml"), $"<list {SchemaHint}../list.xsd\"><item id=\"70000\"/></list>");
        var valid = Write(Path.Combine("nested", "valid.xml"), $"<list {SchemaHint}../list.xsd\"><item id=\"1\"/></list>");

        DatapackXml.Load(valid).Root!.Elements("item").Should().ContainSingle();
        var act = () => DatapackXml.Load(broken);
        act.Should().Throw<InvalidDataException>();
    }

    [Fact]
    public void A_file_that_names_no_schema_is_loaded_without_a_check()
    {
        var path = Write("plain.xml", "<list><anything whatever=\"x\"/></list>");

        var document = DatapackXml.Load(path);

        document.Root!.Element("anything").Should().NotBeNull();
    }

    [Fact]
    public void A_file_that_names_a_schema_which_does_not_exist_is_refused()
    {
        var path = Write("absent.xml", $"<list {SchemaHint}absent.xsd\"></list>");

        var act = () => DatapackXml.Load(path);

        act.Should().Throw<InvalidDataException>().WithMessage("*absent.xsd*does not exist*");
    }

    [Fact]
    public void A_file_that_is_not_well_formed_is_refused_as_xml()
    {
        var path = Write("unclosed.xml", $"<list {SchemaHint}list.xsd\"><item id=\"1\"></list>");

        var act = () => DatapackXml.Load(path);

        act.Should().Throw<XmlException>();
    }

    private string Write(string name, string content)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllText(path, content);
        return path;
    }
}
