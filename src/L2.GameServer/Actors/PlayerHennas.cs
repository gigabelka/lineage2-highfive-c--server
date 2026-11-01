#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Player.java (getHennaEmptySlots, addHenna, removeHenna, recalcHennaStats,
// getHenna and restoreHenna) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Data;

namespace L2.GameServer.Actors;

/// <summary>
/// The hennas (the High Five symbols) a character wears: three slots, fewer for a class that has not taken its first profession. A change of the slots is
/// read by the <see cref="Stats.HennaFunc"/> functions when an attribute is calculated, so nothing has to be recomputed here.
/// </summary>
public sealed partial class Player
{
    /// <summary>The number of henna slots of the reference's client, three when the class has its first profession.</summary>
    public const int HennaSlotCount = 3;

    private readonly Henna?[] _hennas = new Henna?[HennaSlotCount];

    /// <summary>The hennas in their slots, in slot order; null for an empty slot.</summary>
    public IReadOnlyList<Henna?> HennaSlots => _hennas;

    /// <summary>The slots the class may use: none until its first profession, two after it and three after the second.</summary>
    public int TotalHennaSlots => PlayerClasses.LevelOf(ClassId) switch
    {
        0 => 0,
        1 => 2,
        _ => 3,
    };

    /// <summary>The number of slots the character may still fill.</summary>
    public int EmptyHennaSlots => Math.Max(0, TotalHennaSlots - _hennas.Count(henna => henna is not null));

    /// <summary>
    /// The total bonus the worn hennas give to one attribute. Each step is capped at five, as the reference caps it, so hennas that add beyond five give
    /// no more.
    /// </summary>
    public int HennaBonus(BaseStat attribute)
    {
        var total = 0;
        foreach (var henna in _hennas)
        {
            if (henna is not null)
            {
                total = Math.Min(total + henna.Bonus(attribute), Hennas.MaximumBonus);
            }
        }

        return total;
    }

    /// <summary>Whether the character wears at least one henna.</summary>
    public bool HasHennas => _hennas.Any(henna => henna is not null);

    /// <summary>The henna in a slot, numbered from one, or null when the slot is empty or out of range.</summary>
    public Henna? HennaInSlot(int slot) => slot is >= 1 and <= HennaSlotCount ? _hennas[slot - 1] : null;

    /// <summary>Puts a henna in the first empty slot. The caller checks the class and the dyes.</summary>
    /// <returns>Whether a slot was free.</returns>
    public bool AddHenna(Henna henna)
    {
        for (var slot = 0; slot < HennaSlotCount; slot++)
        {
            if (_hennas[slot] is null)
            {
                _hennas[slot] = henna;
                return true;
            }
        }

        return false;
    }

    /// <summary>Takes the henna of a slot, numbered from one, out of the character and returns it, or null when the slot is empty.</summary>
    public Henna? RemoveHenna(int slot)
    {
        if (slot is < 1 or > HennaSlotCount)
        {
            return null;
        }

        var henna = _hennas[slot - 1];
        _hennas[slot - 1] = null;
        return henna;
    }

    /// <summary>Fills the slots from what the store keeps for the character. A slot out of range, or a dye the datapack no longer holds, is skipped.</summary>
    public void RestoreHennas(IEnumerable<(int Slot, Henna Henna)> hennas)
    {
        Array.Clear(_hennas);
        foreach (var (slot, henna) in hennas)
        {
            if (slot is >= 1 and <= HennaSlotCount)
            {
                _hennas[slot - 1] = henna;
            }
        }
    }
}
