#nullable enable
namespace L2.GameServer.Characters;

/// <summary>
/// One worn henna, as <c>character_hennas</c> keeps it: the slot, numbered from one, and the dye's id. The reference also stores the class index of the
/// slot; the port has no dual class, so the store writes the first class's index, zero.
/// </summary>
/// <param name="Slot">The henna slot, from one to three.</param>
/// <param name="SymbolId">The dye id of the henna.</param>
public sealed record StoredHenna(int Slot, int SymbolId);
