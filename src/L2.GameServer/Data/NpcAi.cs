#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/ai/AIType.java (the kinds of artificial intelligence) and entity/actor/templates/NpcTemplate.java (the AI attributes of the template: its type, its aggro and clan help ranges, and whether it attacks on sight) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Xml;

namespace L2.GameServer.Data;

/// <summary>The kinds of artificial intelligence a monster's template names in its <c>ai</c> element.</summary>
public enum AiType
{
    Fighter,
    Balanced,
    Mage,
    Healer,
    Archer,
    Corpse,
}

/// <summary>
/// The AI attributes of an NPC template: its kind, the distance in which it sees a character to attack (<see cref="AggroRange"/>), the distance in which its
/// clan answers its attack (<see cref="ClanHelpRange"/>), and whether it attacks a character on sight (<see cref="IsAggressive"/>). A template with no
/// <c>ai</c> element has a fighter that is not aggressive and sees nothing.
/// </summary>
/// <param name="Type">The kind of AI. A name the port does not know is read as a fighter, the reference's default.</param>
/// <param name="AggroRange">The distance, in units, in which the NPC sees a character.</param>
/// <param name="ClanHelpRange">The distance, in units, in which the NPC's clan answers an attack on it.</param>
/// <param name="IsAggressive">Whether the NPC attacks a character it sees, not only one that attacked it.</param>
public sealed record NpcAi(AiType Type, int AggroRange, int ClanHelpRange, bool IsAggressive)
{
    /// <summary>Reads the AI attributes of a template.</summary>
    public static NpcAi From(NpcTemplate template)
    {
        var ai = template.Source.Element("ai");
        var type = ai?.Attribute("type")?.Value;
        return new NpcAi(
            type is not null && Enum.TryParse<AiType>(type, ignoreCase: true, out var parsed) ? parsed : AiType.Fighter,
            ai?.IntAttribute("aggroRange", 0) ?? 0,
            ai?.IntAttribute("clanHelpRange", 0) ?? 0,
            ai?.BoolAttribute("isAggressive", defaultValue: false) ?? false);
    }
}
