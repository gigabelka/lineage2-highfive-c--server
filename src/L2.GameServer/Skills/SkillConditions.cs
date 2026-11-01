#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/conditions/ConditionPlayerCanResurrect.java, ConditionPlayerCanSummon.java, ConditionTargetRace.java and ConditionUsingItemType.java (the four checks the first effect wave reads) and java/org/l2jmobius/gameserver/mechanics/conditions/Condition.java (the all, any and not trees) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Documents.Registries;
using L2.GameServer.Items;

namespace L2.GameServer.Skills;

/// <summary>
/// Evaluates the conditions of a skill level and of an effect against the caster, the creature the skill is cast at, and the skill. The trees are the
/// datapack's: all, any and not, over the attribute checks of a <c>player</c>, <c>target</c> and <c>using</c> element.
/// </summary>
/// <remarks>
/// The first effect wave evaluates the checks of the trainers' skills that the port's state can answer: the resurrection and the summon of a character, the
/// race of a target, and the weapon of a monster. Every other check throws <see cref="NotSupportedException"/>, so a skill that needs one is refused before it
/// takes effect, rather than accepted without its check. The weapon of a character is one of them: its item templates, with their weapon type, come with
/// M9a. The reference's messages for a failed check are not sent.
/// </remarks>
public static class SkillConditions
{
    /// <summary>Whether the condition holds for the caster, the creature it is applied to, and the skill, when there is one.</summary>
    /// <exception cref="NotSupportedException">The condition has a check the port does not evaluate yet.</exception>
    public static bool Check(ConditionNode condition, Creature effector, Creature? effected, Skill? skill) => condition switch
    {
        ConditionAll all => all.Conditions.All(child => Check(child, effector, effected, skill)),
        ConditionAny any => any.Conditions.Any(child => Check(child, effector, effected, skill)),
        ConditionNot not => !Check(not.Condition, effector, effected, skill),
        ConditionCheck check => CheckAttribute(check, effector, effected, skill),
        _ => throw new NotSupportedException($"The condition {condition.GetType().Name} is not a condition of the datapack."),
    };

    private static bool CheckAttribute(ConditionCheck check, Creature effector, Creature? effected, Skill? skill)
    {
        if (ConditionRegistry.Find(check.Scope, check.Name) is null)
        {
            throw new InvalidDataException($"{check.Scope} has no condition {check.Name}; the reference drops it, the port refuses it.");
        }

        var name = check.Name.ToLowerInvariant();
        return (check.Scope, name) switch
        {
            (ConditionScope.Player, "canresurrect") => ExpectedValue(check, CanResurrect(effected, skill)),
            (ConditionScope.Player, "cansummon") => ExpectedValue(check, CanSummon(effector)),
            (ConditionScope.Target, "race") => effected is not null && RaceOf(effected) == CreatureRaces.Datapack.Parse(check.Value),
            (ConditionScope.Using, "kind") => UsingKind(check.Value, effector),
            _ => throw new NotSupportedException($"The {check.Scope} condition {check.Name} is not evaluated yet."),
        };
    }

    /// <summary>
    /// The reference's <c>player canResurrect</c>: whether the creature is a dead character or summon that can be raised. A skill that affects an area
    /// does not check it, and a creature that is not a character or a summon can be raised. The siege and the pet checks are not ported.
    /// </summary>
    private static bool CanResurrect(Creature? effected, Skill? skill)
    {
        if (skill?.AffectRange > 0)
        {
            return true;
        }

        if (effected is null)
        {
            return false;
        }

        return effected switch
        {
            Player player => player.IsDead && !player.IsResurrectionBlocked && !player.IsReviveRequested,
            Summon summon => summon.IsDead && !summon.IsResurrectionBlocked,
            _ => true,
        };
    }

    /// <summary>
    /// The reference's <c>player canSummon</c>: a character that has no summon, which a summon skill needs. The mount check and the spawn and teleport
    /// protection are not ported, and the reference's reconnect check, for a summon that was saved, is not either.
    /// </summary>
    private static bool CanSummon(Creature effector) => effector is Player player && player.Summon is null;

    /// <summary>
    /// The reference's <c>using kind</c> (<c>ConditionUsingItemType</c>). The names are weapon classes and armour classes. A monster has one class, its
    /// attack type, and wears no armour. A character's armour is read from its chest and legs as the reference reads them, and its weapon and its other
    /// worn pieces by their classes.
    /// </summary>
    private static bool UsingKind(string kinds, Creature effector)
    {
        var weapons = new HashSet<WeaponType>();
        var armours = new HashSet<ArmorType>();
        foreach (var name in kinds.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries))
        {
            if (Enum.TryParse<WeaponType>(name, ignoreCase: true, out var weapon))
            {
                weapons.Add(weapon);
            }

            if (Enum.TryParse<ArmorType>(name, ignoreCase: true, out var armour))
            {
                armours.Add(armour);
            }
        }

        // A light, heavy or magic name makes the check an armour check, as the reference's mask does. A monster wears no armour, so it holds for none.
        var armourCheck = armours.Contains(ArmorType.Light) || armours.Contains(ArmorType.Heavy) || armours.Contains(ArmorType.Magic);
        if (effector is not Player player)
        {
            return !armourCheck && weapons.Contains(effector.AttackType);
        }

        var inventory = player.Inventory;
        if (armourCheck)
        {
            var chest = inventory.ItemInSlot(Paperdoll.Chest);
            var legs = inventory.ItemInSlot(Paperdoll.Legs);
            if (chest is null && legs is null)
            {
                return armours.Contains(ArmorType.None);
            }

            if (chest is not null && legs is null)
            {
                return chest.Template.BodyPart == BodyPart.FullArmor
                    ? armours.Contains(chest.Template.ArmorType)
                    : armours.Contains(ArmorType.None);
            }

            if (chest is not null && legs is not null)
            {
                return chest.Template.ArmorType == legs.Template.ArmorType
                    ? armours.Contains(chest.Template.ArmorType)
                    : armours.Contains(ArmorType.None);
            }
        }

        // The reference's worn mask: the class of the weapon, and the class of every worn armour piece, the shield included.
        return (inventory.Weapon is { } weaponItem && weapons.Contains(weaponItem.Template.WeaponType))
            || inventory.Items.Any(item => item.IsEquipped && item.Template.ArmorType != ArmorType.None && armours.Contains(item.Template.ArmorType));
    }

    /// <summary>The race of a creature, as the reference's <c>getRace</c> gives it: a character's race, or a monster template's.</summary>
    /// <exception cref="NotSupportedException">The creature is a pet, whose race comes with the pets of M10b.</exception>
    private static CreatureRace RaceOf(Creature creature) => creature switch
    {
        Player player => player.Race switch
        {
            Race.Human => CreatureRace.Human,
            Race.Elf => CreatureRace.Elf,
            Race.DarkElf => CreatureRace.DarkElf,
            Race.Orc => CreatureRace.Orc,
            Race.Dwarf => CreatureRace.Dwarf,
            _ => CreatureRace.Kamael,
        },
        Npc npc => npc.Template.Race,
        Servitor servitor => servitor.Template.Race,
        _ => throw new NotSupportedException("The race of a pet comes with the pets of M10b."),
    };

    /// <summary>The check of a boolean attribute: it holds when the value the datapack writes equals the answer.</summary>
    private static bool ExpectedValue(ConditionCheck check, bool answer) =>
        string.Equals(check.Value, "true", StringComparison.OrdinalIgnoreCase) == answer;
}
