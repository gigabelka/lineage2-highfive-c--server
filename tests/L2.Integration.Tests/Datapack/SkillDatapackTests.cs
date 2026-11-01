using FluentAssertions;
using L2.Commons.Config;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Documents.Registries;
using L2.GameServer.Effects;
using L2.GameServer.Skills;
using L2.Integration.Tests.Support;
using Xunit;

namespace L2.Integration.Tests.Datapack;

/// <summary>
/// The skills and effects of M6a against the trimmed datapack: every level of every skill reads into a <see cref="Skill"/> with no effect handler loaded,
/// and the shipped <c>Player.ini</c> gives the settings the port's defaults assume. The datapack is tracked in commit <c>e099a85</c>, so the tests are skipped
/// when <c>data/</c> is absent.
/// </summary>
public sealed class SkillDatapackTests
{
    private static string DatapackData()
    {
        var data = Path.Combine(RepositoryRoot.Value, "data");
        Skip.IfNot(Directory.Exists(data), "The trimmed datapack is not in the working tree (data/ is missing).");
        return data;
    }

    [SkippableFact]
    public void Every_skill_level_of_the_datapack_reads_into_a_skill_without_loading_any_effect_handler()
    {
        var data = DatapackData();
        var registries = new DatapackRegistries(data);
        var settings = SkillSettings.From(IniConfigReader.Parse(string.Empty));
        var skillsDirectory = Path.Combine(data, "stats", "skills");
        var levels = 0;

        foreach (var file in Directory.EnumerateFiles(skillsDirectory, "*.xml", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            foreach (var definition in new SkillDocument(file, registries.EnchantSkillGroups).Read())
            {
                foreach (var template in definition.Templates)
                {
                    var skill = new Skill(template, settings, new DatapackEffectFactory());
                    skill.Id.Should().Be(template.SkillId);
                    levels++;
                }
            }
        }

        levels.Should().BeGreaterThan(65000, "the datapack holds about 65,965 levels, the base and the enchanted ones");
    }

    [SkippableFact]
    public void The_shipped_player_ini_gives_the_settings_the_port_assumes_by_default()
    {
        var path = Path.Combine(RepositoryRoot.Value, "config", "Player.ini");
        Skip.IfNot(File.Exists(path), "The shipped configuration is not in the working tree.");

        var settings = SkillSettings.From(IniConfigReader.Load(path));

        settings.MaxBuffAmount.Should().Be(20);
        settings.MaxTriggeredBuffAmount.Should().Be(12);
        settings.MaxDanceAmount.Should().Be(12);
        settings.EffectTickRatio.Should().Be(666);
        settings.MinAbnormalStateSuccessRate.Should().Be(10);
        settings.MaxAbnormalStateSuccessRate.Should().Be(90);
        settings.DurationOverrides.Should().BeEmpty("EnableModifySkillDuration is False in the shipped file");
        settings.ReuseOverrides.Should().BeEmpty("EnableModifySkillReuse is False in the shipped file");
    }

    [SkippableFact]
    public void The_shipped_catalogue_and_the_registry_name_the_same_165_handlers()
    {
        EffectCatalogue.Count.Should().Be(165);
        EffectCatalogue.Names.Should().OnlyContain(name => EffectRegistry.Find(name) != null);
    }
}
