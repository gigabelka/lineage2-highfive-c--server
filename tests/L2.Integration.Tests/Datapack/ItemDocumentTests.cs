using System.Xml;
using FluentAssertions;
using L2.GameServer.Documents;
using L2.GameServer.Items;
using L2.Integration.Tests.Support;
using Xunit;

namespace L2.Integration.Tests.Datapack;

/// <summary>
/// Every item file of the trimmed datapack reads through <see cref="ItemDocument"/>, and the item registry loads the base files with the custom ones
/// that replace them. The datapack is tracked in commit <c>e099a85</c> (see docs/datapack-trim.md), so the tests are skipped when <c>data/</c> is absent.
/// </summary>
public sealed class ItemDocumentTests
{
    [SkippableFact]
    public void Every_item_file_of_the_trimmed_datapack_reads()
    {
        var items = Path.Combine(DatapackRoot(), "stats", "items");
        var files = Directory.EnumerateFiles(items, "*.xml", SearchOption.AllDirectories).Order(StringComparer.Ordinal).ToList();
        var failures = new List<string>();
        foreach (var file in files)
        {
            try
            {
                new ItemDocument(file).Read();
            }
            catch (Exception e) when (e is InvalidDataException or XmlException)
            {
                failures.Add(e.Message);
            }
        }

        files.Should().NotBeEmpty();
        failures.Count.Should().Be(0, string.Join(Environment.NewLine, failures.Take(20)));
    }

    [SkippableFact]
    public void The_custom_item_files_replace_the_base_items_they_redefine()
    {
        var registry = new ItemTemplates(Path.Combine(DatapackRoot(), "stats", "items"));

        // 733 is defined in the base file and in custom/00700-00799.xml, and the custom one is the one the reference keeps.
        registry.Find(733).Should().NotBeNull();
        registry.Find(733)!.Name.Should().Be("Endeavor Potion");
        // 50000 is only in custom/wyvern_item.xml, which the reference reads too.
        registry.Find(50000).Should().NotBeNull("custom/wyvern_item.xml is read when CustomItemsLoad is on");
    }

    private static string DatapackRoot()
    {
        var data = Path.Combine(RepositoryRoot.Value, "data");
        Skip.IfNot(Directory.Exists(data), "The trimmed datapack is not in the working tree (data/ is missing).");
        return data;
    }
}
