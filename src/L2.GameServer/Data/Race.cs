#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/enums/creature/Race.java (the first six values) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Data;

/// <summary>
/// The races of a character. The value is the ordinal the client reads, so the order is the reference's. Kamael is kept as a value, not removed,
/// because the datapack's race restrictions name it. No Kamael character can be created or loaded (see PLAN.md, Kamael removal).
/// </summary>
public enum Race
{
    Human,
    Elf,
    DarkElf,
    Orc,
    Dwarf,
    Kamael,
}
