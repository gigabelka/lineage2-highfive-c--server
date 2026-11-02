using System.Xml.Linq;
using FluentAssertions;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Effects;
using L2.GameServer.Skills;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Actors;

/// <summary>
/// The skills an NPC template lists are applied to the creature it makes, as the reference's <c>Creature</c> constructor copies them, and a stat function
/// with a condition is evaluated with the creature: a weapon mastery's <c>using kind</c> bonus follows the weapon in hand.
/// </summary>
public sealed class NpcTemplateSkillsTests
{
    [Fact]
    public void A_template_passive_changes_the_creature()
    {
        var passive = Passive(SkillFixtures.Effect("Buff", funcs: SkillFixtures.Func("mul", "maxHp", 2)));
        var world = WorldFixture.Create(skillTable: Table(passive));

        var withPassive = new TestMonster(world.Registry, 1, NpcFixtures.Mob(99001, skills: [(4408, 1)]));
        var without = new TestMonster(world.Registry, 2, NpcFixtures.Mob(99002));

        ((double)withPassive.MaxHp / without.MaxHp).Should().BeApproximately(2, 0.01);
    }

    [Fact]
    public void A_conditional_function_follows_the_weapon_kind()
    {
        var condition = new ConditionCheck(ConditionScope.Using, "kind", "SWORD");
        var func = new FuncTemplate("add", "pAtk", -1, 17.6, null, condition);
        var passive = Passive(SkillFixtures.Effect("Buff", funcs: func));
        var world = WorldFixture.Create(skillTable: Table(passive));

        var sword = new TestMonster(world.Registry, 1, NpcFixtures.Mob(99002, skills: [(4408, 1)]));
        var dagger = new TestMonster(world.Registry, 2, WithAttackType(NpcFixtures.Mob(99003, skills: [(4408, 1)]), "DAGGER"));

        (sword.PAtk(null) - dagger.PAtk(null)).Should().BeApproximately(17.6, 0.0001);
    }

    private static SkillTemplate Passive(EffectTemplate effect) => SkillFixtures.Level(
        4408,
        values: SkillFixtures.Values(("operateType", "P")),
        effects: SkillFixtures.Scoped(EffectScope.Passive, effect));

    private static SkillTable Table(SkillTemplate template) =>
        new((id, level) => id == 4408 && level == 1 ? template : null, TestSkills.Default, new DatapackEffectFactory());

    private static NpcTemplate WithAttackType(NpcTemplate template, string type)
    {
        var source = new XElement(template.Source);
        source.Element("stats")!.Element("attack")!.SetAttributeValue("type", type);
        return new NpcTemplate(template.Id, template.Name, template.Type, template.Level, source);
    }
}
