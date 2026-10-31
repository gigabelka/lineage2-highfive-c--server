using FluentAssertions;
using L2.Commons.Config;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using Xunit;

namespace L2.GameServer.Tests.Characters;

public sealed class CharacterCreationConfigTests
{
    [Fact]
    public void Forbidden_names_are_split_on_commas_and_empty_entries_are_dropped()
    {
        var config = From(player: "ForbiddenNames = annou,,ammou,");

        config.ForbiddenNames.Should().Equal("annou", "ammou");
    }

    [Fact]
    public void The_name_template_is_read_from_the_game_server_file_and_defaults_to_any_name()
    {
        From(gameServer: "CnameTemplate = [A-Z][a-z]*").NameTemplate.Should().Be("[A-Z][a-z]*");
        From().NameTemplate.Should().Be(".*");
    }

    [Fact]
    public void Each_race_is_allowed_unless_its_file_switches_it_off_and_Kamael_is_never_allowed()
    {
        var config = From(races: "AllowDwarf = False\nAllowOrc = True");

        config.AllowedRaces.Should().BeEquivalentTo(new[] { Race.Human, Race.Elf, Race.DarkElf, Race.Orc });
        config.AllowedRaces.Should().NotContain(Race.Kamael);
    }

    [Fact]
    public void The_starting_vitality_is_capped_at_the_maximum_and_is_zero_when_the_system_is_off()
    {
        From(player: "EnableVitality = True\nStartingVitalityPoints = 30000").StartingVitalityPoints.Should().Be(20_000);
        From(player: "EnableVitality = True\nStartingVitalityPoints = 5000").StartingVitalityPoints.Should().Be(5_000);
        From(player: "EnableVitality = False\nStartingVitalityPoints = 5000").StartingVitalityPoints.Should().Be(0);
    }

    [Fact]
    public void The_starting_title_is_used_only_when_its_file_enables_it()
    {
        From(title: "EnableStartingTitle = True\nStartingTitle = Newbie").StartingTitle.Should().Be("Newbie");
        From(title: "EnableStartingTitle = False\nStartingTitle = Newbie").StartingTitle.Should().BeEmpty();
    }

    private static CharacterCreationConfig From(string gameServer = "", string player = "", string races = "", string title = "") =>
        CharacterCreationConfig.From(
            IniConfigReader.Parse(gameServer),
            IniConfigReader.Parse(player),
            IniConfigReader.Parse(races),
            IniConfigReader.Parse(title));
}
