using FluentAssertions;
using L2.GameServer.Documents;
using Xunit;

namespace L2.GameServer.Tests.Documents;

/// <summary>The skill reader on small files: the levels, the tables, the enchant routes, the effect scopes, the conditions and the refusals.</summary>
public sealed class SkillDocumentTests : IDisposable
{
    private readonly string _directory = Directory.CreateTempSubdirectory("l2-skills-").FullName;

    public void Dispose() => Directory.Delete(_directory, recursive: true);

    [Fact]
    public void Each_base_level_reads_its_own_entry_of_a_table()
    {
        var skill = Read(Skill(1, "levels=\"3\"", "<table name=\"#power\">10 20 30</table><set name=\"power\" val=\"#power\" />")).Single();

        skill.Templates.Select(template => template.Set.GetString("power")).Should().Equal("10", "20", "30");
        skill.Templates.Select(template => template.Level).Should().Equal(1, 2, 3);
    }

    [Fact]
    public void An_enchant_route_adds_one_level_per_step_numbered_from_101()
    {
        var skill = Read(Skill(2, "levels=\"1\" enchantGroup1=\"7\"", "<operateType>A2</operateType>"), new Groups((7, 2))).Single();

        skill.EnchantRoutes.Should().ContainSingle(route => route.Route == 1 && route.GroupId == 7 && route.Levels == 2);
        skill.Templates.Select(template => template.Level).Should().Equal(1, 101, 102);
        skill.Templates.Skip(1).Select(template => template.Route).Should().Equal(1, 1);
    }

    [Fact]
    public void An_enchant_level_without_its_own_effects_takes_the_effects_of_the_last_base_level()
    {
        var skill = Read(Skill(3, "levels=\"1\" enchantGroup1=\"7\"", "<effects><effect name=\"Buff\" time=\"10\" /></effects>"), new Groups((7, 1))).Single();

        var enchant = skill.Templates.Single(template => template.Level == 101);
        enchant.Effects[EffectScope.General].Select(effect => effect.Name).Should().Equal("Buff");
    }

    [Fact]
    public void A_passive_skill_puts_its_plain_effects_in_the_passive_scope()
    {
        var skill = Read(Skill(4, "levels=\"1\"", "<operateType>P</operateType><effects><effect name=\"Buff\" /></effects>")).Single();

        skill.Templates.Single().Effects.Should().ContainKey(EffectScope.Passive);
        skill.Templates.Single().Effects.Should().NotContainKey(EffectScope.General);
    }

    [Fact]
    public void A_block_with_a_scope_puts_its_effects_in_that_scope()
    {
        var skill = Read(Skill(5, "levels=\"1\"", "<startEffects><effect name=\"Heal\" /></startEffects><endEffects><effect name=\"Heal\" /></endEffects>")).Single();

        skill.Templates.Single().Effects.Keys.Should().BeEquivalentTo(new[] { EffectScope.Start, EffectScope.End });
    }

    [Fact]
    public void A_parameter_with_level_values_takes_the_value_of_the_skill_level()
    {
        const string body = "<effects><effect name=\"Heal\"><power><value level=\"1\">5</value><value level=\"2\">7</value></power>"
            + "<param duration=\"30\" /></effect></effects>";
        var skill = Read(Skill(6, "levels=\"2\"", body)).Single();

        var effect = skill.Templates.Single(template => template.Level == 2).Effects[EffectScope.General].Single();
        effect.Parameters.GetString("power").Should().Be("7");
        effect.Parameters.GetString("duration").Should().Be("30");
    }

    [Fact]
    public void A_table_reference_in_an_effect_name_resolves_at_the_level()
    {
        var skill = Read(Skill(7, "levels=\"2\"", "<table name=\"#name\">Buff Stun</table><effects><effect name=\"#name\" /></effects>")).Single();

        skill.Templates.Select(template => template.Effects[EffectScope.General].Single().Name).Should().Equal("Buff", "Stun");
    }

    [Fact]
    public void Conditions_keep_their_and_or_not_structure_and_the_names_as_written()
    {
        const string body = "<conditions msg=\"Not here\"><and><player level=\"5\" SiegeZone=\"true\" /><not><target npcId=\"20583\" /></not></and></conditions>";
        var skill = Read(Skill(8, "levels=\"1\"", body)).Single();

        var block = skill.Templates.Single().Conditions.Single();
        block.Message.Should().Be("Not here");
        var and = block.Condition.Should().BeOfType<ConditionAll>().Subject;
        var player = and.Conditions[0].Should().BeOfType<ConditionAll>().Subject;
        player.Conditions.Should().BeEquivalentTo(
            new[] { new ConditionCheck(ConditionScope.Player, "level", "5"), new ConditionCheck(ConditionScope.Player, "SiegeZone", "true") },
            options => options.WithStrictOrdering());
        and.Conditions[1].Should().BeOfType<ConditionNot>()
            .Which.Condition.Should().Be(new ConditionCheck(ConditionScope.Target, "npcId", "20583"));
    }

    [Fact]
    public void A_table_reference_inside_a_condition_list_resolves_its_first_item_at_the_level()
    {
        const string body = "<table name=\"#npcId\">20583 20584</table><conditions><player npcIdRadius=\"#npcId,150,false\" /></conditions>";
        var skill = Read(Skill(9, "levels=\"2\"", body)).Single();

        var check = skill.Templates.Single(template => template.Level == 2).Conditions.Single().Condition.Should().BeOfType<ConditionCheck>().Subject;
        check.Value.Should().Be("20584,150,false");
    }

    [Fact]
    public void An_and_element_with_a_child_that_names_no_condition_is_refused()
    {
        var act = () => Read(Skill(10, "levels=\"1\"", "<conditions><and><foo /></and></conditions>"));

        act.Should().Throw<InvalidDataException>().WithMessage("*<foo> names no condition*");
    }

    [Fact]
    public void A_func_outside_an_effect_is_refused()
    {
        var act = () => Read(Skill(11, "levels=\"1\"", "<effects><add stat=\"pAtk\" val=\"5\" /></effects>"));

        act.Should().Throw<InvalidDataException>().WithMessage("*sits outside an effect*");
    }

    [Fact]
    public void A_func_inside_an_effect_keeps_its_stat_operation_and_value()
    {
        var skill = Read(Skill(12, "levels=\"1\"", "<effects><effect name=\"Buff\"><add stat=\"pAtk\" val=\"5\" /></effect></effects>")).Single();

        var func = skill.Templates.Single().Effects[EffectScope.General].Single().Funcs.Single();
        func.Should().BeEquivalentTo(new FuncTemplate("add", "pAtk", -1, 5, null, null));
    }

    [Fact]
    public void A_table_too_short_for_the_levels_is_refused()
    {
        var act = () => Read(Skill(13, "levels=\"3\"", "<table name=\"#power\">10 20</table><set name=\"power\" val=\"#power\" />"));

        act.Should().Throw<InvalidDataException>().WithMessage("*has 2 values*level 3*");
    }

    [Fact]
    public void An_enchant_group_the_datapack_does_not_have_is_refused()
    {
        var act = () => Read(Skill(14, "levels=\"1\" enchantGroup1=\"99\"", string.Empty), new Groups());

        act.Should().Throw<InvalidDataException>().WithMessage("*enchant group 99*");
    }

    [Fact]
    public void A_restoration_keeps_the_items_of_its_own_level()
    {
        const string body = "<effects><effect name=\"RestorationRandom\"><items><value level=\"1\"><item chance=\"50\">"
            + "<item id=\"57\" count=\"10\" minEnchant=\"1\" maxEnchant=\"2\" /></item></value></items></effect></effects>";
        var skill = Read(Skill(15, "levels=\"1\"", body)).Single();

        var effect = skill.Templates.Single().Effects[EffectScope.General].Single();
        effect.RestorationItems.Should().ContainSingle()
            .Which.Should().BeEquivalentTo(new RestorationGroup(50, [new RestorationItem(57, 10, 1, 2)]));
    }

    [Fact]
    public void A_skill_file_names_no_root_list_and_reads_nothing()
    {
        var path = Write("empty.xml", "<?xml version=\"1.0\" encoding=\"UTF-8\"?><other />");

        new SkillDocument(path, new Groups()).Read().Should().BeEmpty();
    }

    private IReadOnlyList<SkillDefinition> Read(string xml, IEnchantSkillGroups? groups = null) =>
        new SkillDocument(Write($"{Guid.NewGuid():N}.xml", xml), groups ?? new Groups()).Read();

    /// <summary>A file with one skill: its id, its attributes beyond the name and the levels, and its body.</summary>
    private static string Skill(int id, string attributes, string body) =>
        $"<?xml version=\"1.0\" encoding=\"UTF-8\"?><list><skill id=\"{id}\" name=\"Test {id}\" {attributes}>{body}</skill></list>";

    private string Write(string name, string content)
    {
        var path = Path.Combine(_directory, name);
        File.WriteAllText(path, content);
        return path;
    }

    /// <summary>Enchant groups by id, with the number of steps each one holds.</summary>
    private sealed class Groups : IEnchantSkillGroups
    {
        private readonly Dictionary<int, int> _sizes;

        public Groups(params (int Id, int Steps)[] groups) => _sizes = groups.ToDictionary(group => group.Id, group => group.Steps);

        public int? GroupSize(int groupId) => _sizes.TryGetValue(groupId, out var steps) ? steps : null;
    }
}
