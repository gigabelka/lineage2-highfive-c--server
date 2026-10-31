using System.Xml;
using FluentAssertions;
using L2.Commons.Xml;
using L2.Integration.Tests.Support;
using Xunit;

namespace L2.Integration.Tests.Datapack;

/// <summary>
/// Every file of the trimmed datapack that names a schema matches it. The check is the loader's own, <see cref="DatapackXml"/>, so a file the loaders
/// would refuse fails here first, with its errors listed. The datapack is tracked in commit <c>e099a85</c> (see docs/datapack-trim.md), so the test is
/// skipped when <c>data/</c> is absent.
/// </summary>
public sealed class DatapackSchemaTests
{
    [SkippableFact]
    public void Every_datapack_file_that_names_a_schema_matches_it()
    {
        var data = Path.Combine(RepositoryRoot.Value, "data");
        Skip.IfNot(Directory.Exists(data), "The trimmed datapack is not in the working tree (data/ is missing).");

        var files = Directory.EnumerateFiles(data, "*.xml", SearchOption.AllDirectories)
            .Where(path => File.ReadAllText(path).Contains("noNamespaceSchemaLocation", StringComparison.Ordinal))
            .Order(StringComparer.Ordinal)
            .ToList();
        var failures = new List<string>();
        foreach (var file in files)
        {
            try
            {
                DatapackXml.Load(file);
            }
            catch (Exception e) when (e is InvalidDataException or XmlException)
            {
                failures.Add(e.Message);
            }
        }

        files.Should().NotBeEmpty("the datapack names schemas in its files");
        failures.Should().BeEmpty();
    }
}
