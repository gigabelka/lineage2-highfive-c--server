using System.Xml;
using FluentAssertions;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.Integration.Tests.Support;
using Xunit;

namespace L2.Integration.Tests.Datapack;

/// <summary>
/// Every skill file of the trimmed datapack reads through <see cref="SkillDocument"/>. The datapack is tracked in commit <c>e099a85</c> (see
/// docs/datapack-trim.md), so the test is skipped when <c>data/</c> is absent.
/// </summary>
public sealed class SkillDocumentTests
{
    [SkippableFact]
    public void Every_skill_file_of_the_trimmed_datapack_reads()
    {
        var data = Path.Combine(RepositoryRoot.Value, "data");
        Skip.IfNot(Directory.Exists(data), "The trimmed datapack is not in the working tree (data/ is missing).");

        var groups = EnchantSkillGroups.Load(Path.Combine(data, "EnchantSkillGroups.xml"));
        var files = Directory.EnumerateFiles(Path.Combine(data, "stats", "skills"), "*.xml", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .ToList();
        var failures = new List<string>();
        var skills = 0;
        var levels = 0;
        foreach (var file in files)
        {
            try
            {
                var definitions = new SkillDocument(file, groups).Read();
                skills += definitions.Count;
                levels += definitions.Sum(definition => definition.Templates.Count);
            }
            catch (Exception e) when (e is InvalidDataException or XmlException)
            {
                failures.Add(e.Message);
            }
        }

        files.Should().NotBeEmpty();
        failures.Count.Should().Be(0, string.Join(Environment.NewLine, failures.Take(20)));
        skills.Should().BeGreaterThan(0);
        levels.Should().BeGreaterThan(skills, "every skill has at least one level");
    }
}
