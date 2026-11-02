#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Creature.java (the item reuse time stamps: getItemRemainingReuseTime,
// addTimeStampItem and getReuseDelayOnGroup), java/org/l2jmobius/gameserver/entity/actor/holders/creature/TimeStamp.java and
// network/clientpackets/UseItem.java (the reuse check of a used item) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Items;
using L2.GameServer.Time;

namespace L2.GameServer.Actors;

/// <summary>
/// The reuse delays of the items a character has used, as the reference's item time stamps: a used item is disabled until its delay passes, and so are the
/// items of its shared group. The stamps are kept in game ticks while the character plays and are written as wall-clock times, so that a delay that is still
/// running when the character leaves the world goes on when it comes back. The reference keeps the stamps of the skills the same way; the port keeps those
/// in <see cref="Creature"/> only for the session.
/// </summary>
public sealed partial class Player
{
    /// <summary>The reuse delay of one used item: the item and its shared group, the delay and the game tick it ends on.</summary>
    public readonly record struct ItemReuseStamp(int ItemId, int ItemObjectId, int SharedReuseGroup, int ReuseMs, int EndTick);

    private readonly Dictionary<int, ItemReuseStamp> _itemReuse = [];

    /// <summary>The stamps of the items the character has used, by object id. A stamp whose delay has passed is still here until the character is saved.</summary>
    public IReadOnlyDictionary<int, ItemReuseStamp> ItemReuseStamps => _itemReuse;

    /// <summary>
    /// The time left in the reuse delay of an item, in milliseconds, or -1 when the item has no stamp at all. A stamp whose delay has passed has nothing
    /// left, as the reference's <c>TimeStamp.getRemaining</c> answers zero. The use of an item is refused while this is above zero.
    /// </summary>
    public long ItemRemainingReuseMs(int objectId) => _itemReuse.TryGetValue(objectId, out var stamp) ? RemainingMs(stamp) : -1;

    /// <summary>
    /// The longest delay still running among the items of a shared reuse group, in milliseconds, or -1 when no item of the group is disabled. The reference
    /// returns the first stamp of the group that is still running; the port takes the longest, since the group's items cannot be used twice concurrently.
    /// </summary>
    public long ReuseDelayOnGroupMs(int group)
    {
        if (group <= 0)
        {
            return -1;
        }

        var longest = 0L;
        foreach (var stamp in _itemReuse.Values)
        {
            if (stamp.SharedReuseGroup == group)
            {
                longest = Math.Max(longest, RemainingMs(stamp));
            }
        }

        return longest > 0 ? longest : -1;
    }

    /// <summary>Starts the reuse delay of an item the character has just used, from the current tick.</summary>
    public void AddItemTimeStamp(ItemInstance item, int reuseMs) =>
        _itemReuse[item.ObjectId] = new ItemReuseStamp(
            item.ItemId,
            item.ObjectId,
            item.Template.SharedReuseGroup,
            reuseMs,
            Registry.Clock.GameTicks + (reuseMs / GameTimeTaskManager.MillisInTick));

    /// <summary>
    /// Restores a stamp the store holds. A stamp with ten milliseconds or less left is dropped, as the reference drops it when it restores a character.
    /// </summary>
    public void RestoreItemTimeStamp(ItemInstance item, int reuseMs, long endSystemTimeMs)
    {
        var remaining = endSystemTimeMs - Registry.Clock.NowMs;
        if (remaining <= 10)
        {
            return;
        }

        _itemReuse[item.ObjectId] = new ItemReuseStamp(
            item.ItemId,
            item.ObjectId,
            item.Template.SharedReuseGroup,
            reuseMs,
            Registry.Clock.GameTicks + (int)(remaining / GameTimeTaskManager.MillisInTick));
    }

    /// <summary>
    /// The stamps still in force, with the wall-clock time, in milliseconds since the epoch, at which each one ends. The store writes these when the
    /// character leaves the world.
    /// </summary>
    public IReadOnlyList<(ItemReuseStamp Stamp, long EndSystemTimeMs)> ItemReuseToSave()
    {
        var now = Registry.Clock.NowMs;
        var stamps = new List<(ItemReuseStamp, long)>();
        foreach (var stamp in _itemReuse.Values)
        {
            var remaining = RemainingMs(stamp);
            if (remaining > 0)
            {
                stamps.Add((stamp, now + remaining));
            }
        }

        return stamps;
    }

    private long RemainingMs(ItemReuseStamp stamp)
    {
        var remaining = (stamp.EndTick - Registry.Clock.GameTicks) * (long)GameTimeTaskManager.MillisInTick;
        return remaining > 0 ? remaining : 0;
    }
}
