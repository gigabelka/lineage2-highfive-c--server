#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/enums/player/PlayerClass.java (the ids, the two flags, the race and the
// parent of every class except the Kamael classes 123 to 136, which are not ported) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Data;

/// <summary>One player class: its id, the name the reference gives it, its race, the two flags of the reference and the class it is promoted from.</summary>
public sealed record PlayerClassInfo(int Id, string Name, Race Race, bool IsMage, bool IsSummoner, int? ParentId);

/// <summary>
/// The player classes that the port keeps, in the reference's order. The Kamael classes are removed (see PLAN.md, Kamael removal), so the table has
/// 89 entries where the reference has 103.
/// </summary>
public static class PlayerClasses
{
    private static readonly PlayerClassInfo[] Table =
    [
        new(0, "FIGHTER", Race.Human, false, false, null),
        new(1, "WARRIOR", Race.Human, false, false, 0),
        new(2, "GLADIATOR", Race.Human, false, false, 1),
        new(3, "WARLORD", Race.Human, false, false, 1),
        new(4, "KNIGHT", Race.Human, false, false, 0),
        new(5, "PALADIN", Race.Human, false, false, 4),
        new(6, "DARK_AVENGER", Race.Human, false, false, 4),
        new(7, "ROGUE", Race.Human, false, false, 0),
        new(8, "TREASURE_HUNTER", Race.Human, false, false, 7),
        new(9, "HAWKEYE", Race.Human, false, false, 7),
        new(10, "MAGE", Race.Human, true, false, null),
        new(11, "WIZARD", Race.Human, true, false, 10),
        new(12, "SORCERER", Race.Human, true, false, 11),
        new(13, "NECROMANCER", Race.Human, true, false, 11),
        new(14, "WARLOCK", Race.Human, true, true, 11),
        new(15, "CLERIC", Race.Human, true, false, 10),
        new(16, "BISHOP", Race.Human, true, false, 15),
        new(17, "PROPHET", Race.Human, true, false, 15),
        new(18, "ELVEN_FIGHTER", Race.Elf, false, false, null),
        new(19, "ELVEN_KNIGHT", Race.Elf, false, false, 18),
        new(20, "TEMPLE_KNIGHT", Race.Elf, false, false, 19),
        new(21, "SWORDSINGER", Race.Elf, false, false, 19),
        new(22, "ELVEN_SCOUT", Race.Elf, false, false, 18),
        new(23, "PLAINS_WALKER", Race.Elf, false, false, 22),
        new(24, "SILVER_RANGER", Race.Elf, false, false, 22),
        new(25, "ELVEN_MAGE", Race.Elf, true, false, null),
        new(26, "ELVEN_WIZARD", Race.Elf, true, false, 25),
        new(27, "SPELLSINGER", Race.Elf, true, false, 26),
        new(28, "ELEMENTAL_SUMMONER", Race.Elf, true, true, 26),
        new(29, "ORACLE", Race.Elf, true, false, 25),
        new(30, "ELDER", Race.Elf, true, false, 29),
        new(31, "DARK_FIGHTER", Race.DarkElf, false, false, null),
        new(32, "PALUS_KNIGHT", Race.DarkElf, false, false, 31),
        new(33, "SHILLIEN_KNIGHT", Race.DarkElf, false, false, 32),
        new(34, "BLADEDANCER", Race.DarkElf, false, false, 32),
        new(35, "ASSASSIN", Race.DarkElf, false, false, 31),
        new(36, "ABYSS_WALKER", Race.DarkElf, false, false, 35),
        new(37, "PHANTOM_RANGER", Race.DarkElf, false, false, 35),
        new(38, "DARK_MAGE", Race.DarkElf, true, false, null),
        new(39, "DARK_WIZARD", Race.DarkElf, true, false, 38),
        new(40, "SPELLHOWLER", Race.DarkElf, true, false, 39),
        new(41, "PHANTOM_SUMMONER", Race.DarkElf, true, true, 39),
        new(42, "SHILLIEN_ORACLE", Race.DarkElf, true, false, 38),
        new(43, "SHILLIEN_ELDER", Race.DarkElf, true, false, 42),
        new(44, "ORC_FIGHTER", Race.Orc, false, false, null),
        new(45, "ORC_RAIDER", Race.Orc, false, false, 44),
        new(46, "DESTROYER", Race.Orc, false, false, 45),
        new(47, "ORC_MONK", Race.Orc, false, false, 44),
        new(48, "TYRANT", Race.Orc, false, false, 47),
        new(49, "ORC_MAGE", Race.Orc, true, false, null),
        new(50, "ORC_SHAMAN", Race.Orc, true, false, 49),
        new(51, "OVERLORD", Race.Orc, true, false, 50),
        new(52, "WARCRYER", Race.Orc, true, false, 50),
        new(53, "DWARVEN_FIGHTER", Race.Dwarf, false, false, null),
        new(54, "SCAVENGER", Race.Dwarf, false, false, 53),
        new(55, "BOUNTY_HUNTER", Race.Dwarf, false, false, 54),
        new(56, "ARTISAN", Race.Dwarf, false, false, 53),
        new(57, "WARSMITH", Race.Dwarf, false, false, 56),
        new(88, "DUELIST", Race.Human, false, false, 2),
        new(89, "DREADNOUGHT", Race.Human, false, false, 3),
        new(90, "PHOENIX_KNIGHT", Race.Human, false, false, 5),
        new(91, "HELL_KNIGHT", Race.Human, false, false, 6),
        new(92, "SAGITTARIUS", Race.Human, false, false, 9),
        new(93, "ADVENTURER", Race.Human, false, false, 8),
        new(94, "ARCHMAGE", Race.Human, true, false, 12),
        new(95, "SOULTAKER", Race.Human, true, false, 13),
        new(96, "ARCANA_LORD", Race.Human, true, true, 14),
        new(97, "CARDINAL", Race.Human, true, false, 16),
        new(98, "HIEROPHANT", Race.Human, true, false, 17),
        new(99, "EVA_TEMPLAR", Race.Elf, false, false, 20),
        new(100, "SWORD_MUSE", Race.Elf, false, false, 21),
        new(101, "WIND_RIDER", Race.Elf, false, false, 23),
        new(102, "MOONLIGHT_SENTINEL", Race.Elf, false, false, 24),
        new(103, "MYSTIC_MUSE", Race.Elf, true, false, 27),
        new(104, "ELEMENTAL_MASTER", Race.Elf, true, true, 28),
        new(105, "EVA_SAINT", Race.Elf, true, false, 30),
        new(106, "SHILLIEN_TEMPLAR", Race.DarkElf, false, false, 33),
        new(107, "SPECTRAL_DANCER", Race.DarkElf, false, false, 34),
        new(108, "GHOST_HUNTER", Race.DarkElf, false, false, 36),
        new(109, "GHOST_SENTINEL", Race.DarkElf, false, false, 37),
        new(110, "STORM_SCREAMER", Race.DarkElf, true, false, 40),
        new(111, "SPECTRAL_MASTER", Race.DarkElf, true, true, 41),
        new(112, "SHILLIEN_SAINT", Race.DarkElf, true, false, 43),
        new(113, "TITAN", Race.Orc, false, false, 46),
        new(114, "GRAND_KHAVATARI", Race.Orc, false, false, 48),
        new(115, "DOMINATOR", Race.Orc, true, false, 51),
        new(116, "DOOMCRYER", Race.Orc, true, false, 52),
        new(117, "FORTUNE_SEEKER", Race.Dwarf, false, false, 55),
        new(118, "MAESTRO", Race.Dwarf, false, false, 57),
    ];

    private static readonly Dictionary<int, PlayerClassInfo> ById = Table.ToDictionary(player => player.Id);

    public static IReadOnlyList<PlayerClassInfo> All { get; } = Table;

    /// <summary>The class with this id, or null when the id is not a class of this port.</summary>
    public static PlayerClassInfo? Find(int id) => ById.GetValueOrDefault(id);

    /// <summary>
    /// How far a class is from its base class: zero for a base class, one for a first profession, two for a second and three for a third, which is the
    /// reference's <c>PlayerClass.level</c>. The henna slots are counted by it.
    /// </summary>
    public static int LevelOf(int classId)
    {
        var level = 0;
        var current = Find(classId);
        while (current?.ParentId is { } parent)
        {
            level++;
            current = Find(parent);
        }

        return level;
    }

    /// <summary>The class with this id.</summary>
    /// <exception cref="KeyNotFoundException">The id is not a class of this port.</exception>
    public static PlayerClassInfo Get(int id) => Find(id) ?? throw new KeyNotFoundException($"Player class {id} is not part of this port.");
}
