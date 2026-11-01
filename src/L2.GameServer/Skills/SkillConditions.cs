#nullable enable
// Ported from L2J Mobius CT 2.6 of the conditions the port evaluates: java/org/l2jmobius/gameserver/mechanics/conditions/{ConditionPlayerCanResurrect,ConditionPlayerCanSummon,
// ConditionTargetRace,ConditionUsingItemType,ConditionPlayerRace,ConditionPlayerLevel,ConditionPlayerLevelRange,ConditionPlayerSex,ConditionPlayerPkCount,
// ConditionPlayerIsHero,ConditionPlayerIsPvpFlagged,ConditionPlayerState,ConditionPlayerFlyMounted,ConditionPlayerVehicleMounted,ConditionPlayerSubclass,
// ConditionPlayerInstanceId,ConditionPlayerPledgeClass,ConditionPlayerHasCastle,ConditionPlayerHasClanHall,ConditionPlayerHasFort,ConditionPlayerSiegeSide,
// ConditionSiegeZone,ConditionPlayerCloakStatus,ConditionPlayerInsideZoneId,ConditionCategoryType,ConditionPlayerWeight,ConditionPlayerInvSize,
// ConditionPlayerHp,ConditionPlayerMp,ConditionPlayerCp,ConditionPlayerTransformationId,ConditionPlayerAgathionId,ConditionPlayerSouls,ConditionPlayerCharges,
// ConditionPlayerHasPet,ConditionPlayerCanEscape,ConditionPlayerCanTransform,ConditionPlayerCanUntransform,ConditionPlayerCanTakeFort,ConditionPlayerCanSweep,
// ConditionPlayerCanCreateBase,ConditionPlayerCanCreateOutpost,ConditionPlayerCanRefuelAirship,ConditionPlayerCanSummonSiegeGolem,ConditionPlayerCanTakeCastle,
// ConditionPlayerCallPc,ConditionPlayerClassIdRestriction,ConditionPlayerActiveSkillId,ConditionPlayerActiveEffectId,ConditionTargetLevel,
// ConditionTargetLevelRange,ConditionTargetPlayable,ConditionTargetNpcId,ConditionTargetMyPartyExceptMe,ConditionTargetClassIdRestriction} (MIT,
// Copyright (c) 2013 L2jMobius) and java/org/l2jmobius/gameserver/mechanics/conditions/Condition.java (the all, any and not trees).
// See NOTICE in the repository root.
using System.Globalization;
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Documents.Registries;
using L2.GameServer.Items;

namespace L2.GameServer.Skills;

/// <summary>
/// Evaluates the conditions of a skill level, of an effect and of an item against the caster, the creature it is applied to, and the skill. The trees are the
/// datapack's: all, any and not, over the attribute checks of a <c>player</c>, <c>target</c>, <c>using</c> and <c>game</c> element.
/// </summary>
/// <remarks>
/// The checks that the port's state cannot answer throw <see cref="NotSupportedException"/>, so a skill or an item that needs one is refused before it
/// changes anything, rather than accepted without its check. The state the port does not have gives the reference's answer for an absent feature: there is
/// no hero, no PvP flag, no transformation, no agathion, no clan, no castle, no fort and no territory war, so the checks that read them see none. The
/// reference's messages for a failed check are not sent.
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
            // The checks the first effect wave had, and the ones the item use adds.
            (ConditionScope.Player, "canresurrect") => ExpectedValue(check, CanResurrect(effected, skill)),
            (ConditionScope.Player, "cansummon") => ExpectedValue(check, CanSummon(effector)),
            (ConditionScope.Player, "races") => effector is Player racePlayer && Races(check.Value).Contains(racePlayer.Race),
            (ConditionScope.Player, "level") => effector.Level >= Int(check.Value),
            (ConditionScope.Player, "levelrange") => InLevelRange(effector.Level, check.Value),
            (ConditionScope.Player, "sex") => effector is Player sexPlayer && (sexPlayer.IsFemale ? 1 : 0) == Int(check.Value),
            (ConditionScope.Player, "pkcount") => effector is Player pkPlayer && pkPlayer.PkKills <= Int(check.Value),
            (ConditionScope.Player, "ishero") => ExpectedValue(check, false),
            (ConditionScope.Player, "chaotic") => ExpectedValue(check, effector is Player { Karma: > 0 }),
            (ConditionScope.Player, "ispvpflagged") => effector is Player && ExpectedValue(check, false),
            (ConditionScope.Player, "flymounted") => effector is not Player || ExpectedValue(check, false),
            (ConditionScope.Player, "vehiclemounted") => effector is not Player || ExpectedValue(check, false),
            (ConditionScope.Player, "subclass") => effector is not Player || ExpectedValue(check, false),
            (ConditionScope.Player, "instanceid") => false,
            (ConditionScope.Player, "pledgeclass") => false,
            (ConditionScope.Player, "castle") => effector is Player && Int(check.Value) == 0,
            (ConditionScope.Player, "clanhall") => effector is Player && Ints(check.Value).SequenceEqual([0]),
            (ConditionScope.Player, "fort") => effector is Player && Int(check.Value) == 0,
            (ConditionScope.Player, "siegeside") => effector is Player && Int(check.Value) == 0,
            (ConditionScope.Player, "siegezone") => InSiegeZone(check.Value),
            (ConditionScope.Player, "cloakstatus") => effector is Player cloakPlayer && ExpectedValue(check, cloakPlayer.CloakSlotEnabled),
            (ConditionScope.Player, "insidezoneid") => InsideZone(effector, check.Value),
            (ConditionScope.Player, "categorytype") => InCategory(effector, check.Value),
            (ConditionScope.Player, "weight") => UnderWeight(effector, check.Value),
            (ConditionScope.Player, "invsize") => InventoryFits(effector, check.Value),
            (ConditionScope.Player, "hp") => Percent(effector.CurrentHp, effector.MaxHp) <= Double(check.Value),
            (ConditionScope.Player, "mp") => Percent(effector.CurrentMp, effector.MaxMp) <= Double(check.Value),
            (ConditionScope.Player, "cp") => Percent(effector.CurrentCp, effector.MaxCp) >= Double(check.Value),
            (ConditionScope.Player, "transformationid") => effector is Player && Int(check.Value) == 0,
            (ConditionScope.Player, "agathionid") => effector is Player && Int(check.Value) == 0,
            (ConditionScope.Player, "souls") => effector is Player && 0 >= Int(check.Value),
            (ConditionScope.Player, "charges") => effector is Player && 0 >= Int(check.Value),
            (ConditionScope.Player, "haspet") => false,
            (ConditionScope.Player, "callpc") => ExpectedValue(check, effector is Player { IsDead: false } && effected is not Player { IsDead: true }),
            (ConditionScope.Player, "canescape") => ExpectedValue(check, effector is Player { IsDead: false }),
            (ConditionScope.Player, "cantransform") => ExpectedValue(check, effector is Player { IsDead: false }),
            (ConditionScope.Player, "canuntransform") => ExpectedValue(check, effector is Player { IsDead: false }),
            (ConditionScope.Player, "cantakefort") => ExpectedValue(check, false),
            (ConditionScope.Player, "cansweep") => ExpectedValue(check, false),
            (ConditionScope.Player, "cancreatebase") => ExpectedValue(check, false),
            (ConditionScope.Player, "cancreateoutpost") => ExpectedValue(check, false),
            (ConditionScope.Player, "canrefuelairship") => ExpectedValue(check, false),
            (ConditionScope.Player, "cansummonsiegegolem") => ExpectedValue(check, false),
            (ConditionScope.Player, "cantakecastle") => ExpectedValue(check, false),
            (ConditionScope.Player, "class_id_restriction") => effector is Player classPlayer && Ints(check.Value).Contains(classPlayer.ClassId),
            (ConditionScope.Player, "active_skill_id") => effector.SkillLevel(Int(check.Value)) > 0,
            (ConditionScope.Player, "active_skill_id_lvl") => ActiveSkill(effector, check.Value),
            (ConditionScope.Player, "active_effect_id") => effector.Effects.IsAffectedBySkill(Int(check.Value)),
            (ConditionScope.Player, "active_effect_id_lvl") => ActiveEffect(effector, check.Value),

            (ConditionScope.Target, "race") => effected is not null && RaceOf(effected) == CreatureRaces.Datapack.Parse(check.Value),
            (ConditionScope.Target, "level") => effected is not null && effected.Level >= Int(check.Value),
            (ConditionScope.Target, "levelrange") => effected is not null && InLevelRange(effected.Level, check.Value),
            (ConditionScope.Target, "playable") => effected is { IsPlayable: true },
            (ConditionScope.Target, "npcid") => effected is Npc npc && Ints(check.Value).Contains(npc.Template.Id),
            (ConditionScope.Target, "mypartyexceptme") => MyPartyExceptMe(effector, effected, check.Value),
            (ConditionScope.Target, "class_id_restriction") => effected is Player targetClass && Ints(check.Value).Contains(targetClass.ClassId),
            (ConditionScope.Target, "invsize") => effected is Player targetSize && targetSize.NonQuestItemCount <= targetSize.InventoryLimit - Int(check.Value),
            (ConditionScope.Target, "weight") => effected is Player targetWeight && WeightBelow(targetWeight, check.Value),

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

    /// <summary>The races a condition names, as its comma-separated values. A name the port does not know fails the condition.</summary>
    private static HashSet<Race> Races(string value)
    {
        var races = new HashSet<Race>();
        foreach (var name in Split(value))
        {
            if (TryParseRace(name, out var race))
            {
                races.Add(race);
            }
        }

        return races;
    }

    private static bool TryParseRace(string name, out Race race)
    {
        switch (name.ToUpperInvariant())
        {
            case "HUMAN" or "HUMAN_MALE" or "HUMAN_FEMALE":
                race = Race.Human;
                return true;
            case "ELF" or "ELF_MALE" or "ELF_FEMALE":
                race = Race.Elf;
                return true;
            case "DARK_ELF" or "DARKELF" or "DARK_ELF_MALE" or "DARK_ELF_FEMALE":
                race = Race.DarkElf;
                return true;
            case "ORC" or "ORC_MALE" or "ORC_FEMALE":
                race = Race.Orc;
                return true;
            case "DWARF":
                race = Race.Dwarf;
                return true;
            case "KAMAEL" or "KAMAEL_MALE" or "KAMAEL_FEMALE":
                race = Race.Kamael;
                return true;
            default:
                race = default;
                return false;
        }
    }

    /// <summary>The two ends of a level range, as <c>21;85</c> writes them, both included.</summary>
    private static bool InLevelRange(int level, string value)
    {
        var ends = value.Split(';', StringSplitOptions.TrimEntries);
        return ends.Length == 2 && level >= Int(ends[0]) && level <= Int(ends[1]);
    }

    /// <summary>
    /// The reference's <c>siegezone</c> check: whether the creature stands in a castle's or a fort's siege zone. The port has neither, so the answer is the
    /// value of the check's "not in a zone" bit. The territory war's bits never hold, since the port has no territory war.
    /// </summary>
    private static bool InSiegeZone(string value)
    {
        const int notZone = 0x0001;
        const int twChannel = 0x0080;
        const int twProgress = 0x0100;
        var flags = Int(value);
        if ((flags & (twChannel | twProgress)) != 0)
        {
            return false;
        }

        return (flags & notZone) != 0;
    }

    /// <summary>Whether the creature is inside one of the zones a condition names: its <c>insidezoneid</c> check.</summary>
    private static bool InsideZone(Creature creature, string value)
    {
        var ids = Ints(value);
        return creature.Registry.Zones.All.Any(zone => zone.Enabled && ids.Contains(zone.Id) && zone.IsCharacterInside(creature));
    }

    /// <summary>
    /// The reference's <c>categoryType</c> check: whether the class of a character, or the id of a monster, belongs to one of the named categories of
    /// <c>CategoryData.xml</c>. A world without the category data, as a unit test's is, answers false.
    /// </summary>
    private static bool InCategory(Creature creature, string value)
    {
        var categories = creature.Registry.Categories;
        if (categories is null)
        {
            return false;
        }

        var id = creature is Player player ? player.ClassId : creature.ObjectId;
        foreach (var name in Split(value))
        {
            if (categories.Find(name) is { } category && category.ClassIds.Contains(id))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// The reference's <c>weight</c> check: the carried weight against the limit, in per cent, below the value. The bonus weight penalty and the diet mode are
    /// not ported, and a creature with no inventory passes.
    /// </summary>
    private static bool UnderWeight(Creature creature, string value) =>
        creature is not Player player || player.MaxLoad <= 0 || WeightBelow(player, value);

    /// <summary>The carried weight below the named percentage of the limit, for a character with a limit. The target's check answers false without one.</summary>
    private static bool WeightBelow(Player player, string value) =>
        player.MaxLoad > 0 && player.Inventory.Weight * 100 / player.MaxLoad < Int(value);

    /// <summary>The reference's <c>invSize</c> check: the carried, non-quest items against the inventory's limit, less the value.</summary>
    private static bool InventoryFits(Creature creature, string value) =>
        creature is not Player player || player.NonQuestItemCount <= player.InventoryLimit - Int(value);

    /// <summary>The reference's <c>active_skill_id</c> check with a level: the character knows the skill at that level or above.</summary>
    private static bool ActiveSkill(Creature creature, string value)
    {
        var parts = Split(value);
        return parts.Length == 2 && creature.SkillLevel(Int(parts[0])) >= Int(parts[1]);
    }

    /// <summary>The reference's <c>active_effect_id</c> check with a level: the effect of that skill is on the creature at that level or above.</summary>
    private static bool ActiveEffect(Creature creature, string value)
    {
        var parts = Split(value);
        return parts.Length == 2
            && creature.Effects.FindBySkillId(Int(parts[0])) is { } buff
            && buff.Skill.Level >= Int(parts[1]);
    }

    /// <summary>
    /// The reference's <c>target myPartyExceptMe</c>: whether the creature is a character of the effector's party other than the effector. The port has no
    /// party request packets, but it has the party object the bridge forms.
    /// </summary>
    private static bool MyPartyExceptMe(Creature effector, Creature? effected, string value)
    {
        var answer = effector is Player player
            && effected is Player other
            && other != player
            && player.Party is not null
            && player.Party == other.Party;
        return ExpectedValue(new ConditionCheck(ConditionScope.Target, "mypartyexceptme", value), answer);
    }

    /// <summary>The reference's percentage of a vital, as its conditions read it: the value times 100 over the maximum, zero for a zero maximum.</summary>
    private static double Percent(double value, double max) => max > 0 ? value * 100 / max : 0;

    private static int Int(string value) => int.Parse(value.Trim(), CultureInfo.InvariantCulture);

    private static double Double(string value) => double.Parse(value.Trim(), CultureInfo.InvariantCulture);

    private static int[] Ints(string value) => Split(value).Select(Int).ToArray();

    private static string[] Split(string value) =>
        value.Split([',', ';'], StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);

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
