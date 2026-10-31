using FluentAssertions;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using Xunit;

namespace L2.GameServer.Tests.Characters;

public sealed class CharacterNameRulesTests
{
    [Theory]
    [InlineData("H")]
    [InlineData("SixteenCharsOkay")]
    public void A_name_of_one_to_sixteen_characters_passes_the_length_check(string name)
    {
        Rules().Check(name).Should().BeNull();
    }

    [Theory]
    [InlineData("")]
    [InlineData("SeventeenCharsXYZ")]
    public void A_name_of_no_characters_or_more_than_sixteen_is_refused_as_too_long(string name)
    {
        Rules().Check(name).Should().Be(CharacterCreationRefusal.NameTooLong);
    }

    [Theory]
    [InlineData("xAnnoUx")]
    [InlineData("AMMOU")]
    public void A_forbidden_word_is_refused_in_any_case_and_anywhere_in_the_name(string name)
    {
        Rules().Check(name).Should().Be(CharacterCreationRefusal.IncorrectName);
    }

    [Theory]
    [InlineData("Bad Name")]
    [InlineData("a_b")]
    [InlineData("Hero!")]
    public void A_name_with_a_symbol_or_a_space_is_refused(string name)
    {
        Rules().Check(name).Should().Be(CharacterCreationRefusal.IncorrectName);
    }

    [Fact]
    public void The_name_template_must_match_the_whole_name()
    {
        var rules = Rules(nameTemplate: "[A-Z][a-z]{3,}");

        rules.Check("Hero").Should().BeNull();
        rules.Check("hero").Should().Be(CharacterCreationRefusal.IncorrectName, "the first letter is capital");
        rules.Check("Heroes1").Should().Be(CharacterCreationRefusal.IncorrectName, "a digit is outside the template");
        rules.Check("Hero2Hero").Should().Be(CharacterCreationRefusal.IncorrectName);
    }

    [Fact]
    public void An_invalid_template_falls_back_to_any_name_and_says_so()
    {
        var rules = Rules(nameTemplate: "(");

        rules.UsesFallbackPattern.Should().BeTrue();
        rules.Check("Hero").Should().BeNull();
    }

    [Fact]
    public void A_valid_template_is_not_a_fallback()
    {
        Rules().UsesFallbackPattern.Should().BeFalse();
    }

    private static CharacterNameRules Rules(string nameTemplate = ".*") => new(new CharacterCreationConfig(
        NameTemplate: nameTemplate,
        ForbiddenNames: ["annou", "ammou"],
        AllowedRaces: new HashSet<Race> { Race.Human },
        StartingVitalityPoints: 0,
        StartingTitle: string.Empty));
}
