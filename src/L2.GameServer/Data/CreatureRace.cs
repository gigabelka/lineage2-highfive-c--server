#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/enums/creature/Race.java (the races a creature can have, in the reference's order, which the templates and the race conditions name) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Documents;

namespace L2.GameServer.Data;

/// <summary>
/// The races a creature can have, as the reference's enum names them. The first six are the races of a character, which <see cref="Race"/> gives in the
/// client's order; the rest are the races a monster template writes in its <c>race</c> element. The order is the reference's, and
/// <see cref="CreatureRaces.Datapack"/> keeps the names the datapack writes.
/// </summary>
public enum CreatureRace
{
    Human,
    Elf,
    DarkElf,
    Orc,
    Dwarf,
    Kamael,
    Animal,
    Beast,
    Bug,
    CastleGuard,
    Construct,
    Demonic,
    Divine,
    Dragon,
    Elemental,
    Etc,
    Fairy,
    Giant,
    Humanoid,
    Mercenary,
    None,
    Plant,
    SiegeWeapon,
    Undead,
}

/// <summary>The datapack names of <see cref="CreatureRace"/>, as the templates and the race conditions write them.</summary>
public static class CreatureRaces
{
    /// <summary>The datapack name of each race.</summary>
    public static readonly DatapackNames<CreatureRace> Datapack = new(
    [
        "HUMAN", "ELF", "DARK_ELF", "ORC", "DWARF", "KAMAEL",
        "ANIMAL", "BEAST", "BUG", "CASTLE_GUARD", "CONSTRUCT", "DEMONIC", "DIVINE", "DRAGON", "ELEMENTAL", "ETC", "FAIRY", "GIANT", "HUMANOID", "MERCENARY",
        "NONE", "PLANT", "SIEGE_WEAPON", "UNDEAD",
    ]);
}
