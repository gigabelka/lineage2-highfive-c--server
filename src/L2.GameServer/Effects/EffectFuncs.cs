#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/stats/functions/FuncTemplate.java (getFunc, which builds a function from its template with the order the datapack gives or the operation's default) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Documents;
using L2.GameServer.Stats;

namespace L2.GameServer.Effects;

/// <summary>
/// Builds the stat function of a datapack <c>add</c>, <c>sub</c>, <c>mul</c>, <c>div</c>, <c>set</c> or <c>share</c> element. A datapack order of -1 means the
/// operation's default, which is the reference's <c>StatFunction</c> table. The <c>enchant</c> and <c>enchanthp</c> functions belong to the items and come
/// with M9b; a function with a condition is refused until the calculator evaluates conditions, which needs the effector of the buff at the time of the calculation.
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
    /// <exception cref="NotSupportedException">The function is an enchant one, or it has a condition.</exception>
    /// <exception cref="InvalidDataException">The function's operation or its stat is not one the datapack names.</exception>
    public static StatFunc Create(FuncTemplate template, object owner)
    {
        if (template.AttachCondition is not null || template.ApplyCondition is not null)
        {
            throw new NotSupportedException($"The {template.Name} function of {template.Stat} has a condition; the calculator does not evaluate conditions yet.");
        }

        var stat = StatNames.FromXmlName(template.Stat);
        var order = template.Order;
        var value = template.Value;
        return template.Name.ToLowerInvariant() switch
        {
            "add" => new AddFunc(stat, OrderOr(order, AddOrder), owner, value, null),
            "sub" => new SubFunc(stat, OrderOr(order, SubOrder), owner, value, null),
            "mul" => new MulFunc(stat, OrderOr(order, MulOrder), owner, value, null),
            "div" => new DivFunc(stat, OrderOr(order, DivOrder), owner, value, null),
            "set" => new SetFunc(stat, OrderOr(order, SetOrder), owner, value, null),
            "share" => new ShareFunc(stat, OrderOr(order, ShareOrder), owner, value, null),
            "enchant" or "enchanthp" => throw new InvalidOperationException($"The {template.Name} function belongs to an item and is built by EnchantFuncs, not by EffectFuncs."),
            _ => throw new InvalidDataException($"{template.Name} is not a stat function of the datapack."),
        };
    }

    private static int OrderOr(int order, int fallback) => order >= 0 ? order : fallback;
}
