#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/functions/FuncTemplate.java (getFunc, which builds a function from its template with the order the datapack gives or the operation's default) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Documents;
using L2.GameServer.Skills;
using L2.GameServer.Stats;

namespace L2.GameServer.Effects;

/// <summary>
/// Builds the stat function of a datapack <c>add</c>, <c>sub</c>, <c>mul</c>, <c>div</c>, <c>set</c> or <c>share</c> element. A datapack order of -1 means the
/// operation's default, which is the reference's <c>StatFunction</c> table. A function's <c>using kind</c> and the other conditions of its element are kept
/// and evaluated each time the statistic is calculated, so a weapon mastery's bonus follows the weapon the creature has in hand.
/// </summary>
public static class EffectFuncs
{
    private const int AddOrder = 30;
    private const int DivOrder = 20;
    private const int MulOrder = 20;
    private const int SetOrder = 0;
    private const int ShareOrder = 30;
    private const int SubOrder = 30;

    /// <summary>Builds the function of a template, owned by <paramref name="owner"/>.</summary>
    /// <exception cref="InvalidDataException">The function's operation or its stat is not one the datapack names.</exception>
    public static StatFunc Create(FuncTemplate template, object owner)
    {
        var condition = ConditionOf(template);
        var stat = StatNames.FromXmlName(template.Stat);
        var order = template.Order;
        var value = template.Value;
        return template.Name.ToLowerInvariant() switch
        {
            "add" => new AddFunc(stat, OrderOr(order, AddOrder), owner, value, condition),
            "sub" => new SubFunc(stat, OrderOr(order, SubOrder), owner, value, condition),
            "mul" => new MulFunc(stat, OrderOr(order, MulOrder), owner, value, condition),
            "div" => new DivFunc(stat, OrderOr(order, DivOrder), owner, value, condition),
            "set" => new SetFunc(stat, OrderOr(order, SetOrder), owner, value, condition),
            "share" => new ShareFunc(stat, OrderOr(order, ShareOrder), owner, value, condition),
            "enchant" or "enchanthp" => throw new InvalidOperationException($"The {template.Name} function belongs to an item and is built by EnchantFuncs, not by EffectFuncs."),
            _ => throw new InvalidDataException($"{template.Name} is not a stat function of the datapack."),
        };
    }

    private static int OrderOr(int order, int fallback) => order >= 0 ? order : fallback;

    /// <summary>The conditions of a function as one test, or null when the function always applies.</summary>
    private static FuncCondition? ConditionOf(FuncTemplate template)
    {
        var conditions = new List<ConditionNode>(2);
        if (template.AttachCondition is not null)
        {
            conditions.Add(template.AttachCondition);
        }

        if (template.ApplyCondition is not null)
        {
            conditions.Add(template.ApplyCondition);
        }

        return conditions.Count == 0 ? null : new FuncCondition(conditions);
    }

    /// <summary>
    /// A function's conditions, evaluated when the statistic is calculated, as the reference evaluates them. A check the port cannot evaluate makes the
    /// function not apply rather than fail the calculation.
    /// </summary>
    private sealed class FuncCondition(IReadOnlyList<ConditionNode> conditions) : IStatCondition
    {
        public bool Test(Creature effector, Creature? effected, IFormulaSkill? skill)
        {
            try
            {
                var formulaSkill = skill as Skill;
                foreach (var condition in conditions)
                {
                    if (!SkillConditions.Check(condition, effector, effected, formulaSkill))
                    {
                        return false;
                    }
                }

                return true;
            }
            catch (NotSupportedException)
            {
                return false;
            }
        }
    }
}
