#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Player.java (getWarehouse, getFreight, getRefund, getActiveWarehouse,
// getWareHouseLimit and the freight limit) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Items;
using L2.GameServer.Stats;

namespace L2.GameServer.Actors;

/// <summary>
/// The containers of a character other than its inventory: the private warehouse, the freight and the refund. The reference creates them when they are
/// first read and restores the warehouse and the freight from the item table; the port gives them the items the store read when the character enters the
/// world. A container the store had no rows for starts empty.
/// </summary>
public sealed partial class Player
{
    /// <summary>The shipped warehouse places of a dwarf, of any other race, and the shipped freight places, from <c>Player.ini</c>.</summary>
    private const int WarehouseSlotsDwarf = 120;
    private const int WarehouseSlotsNoDwarf = 100;
    private const int FreightSlots = 200;

    private PlayerWarehouse? _warehouse;
    private PlayerFreight? _freight;
    private PlayerRefund? _refund;

    /// <summary>The private warehouse of the character.</summary>
    public PlayerWarehouse Warehouse => _warehouse ??= new PlayerWarehouse(this, [], Registry.ObjectIds.Next);

    /// <summary>The freight: the packages the other characters of the account sent it.</summary>
    public PlayerFreight Freight => _freight ??= new PlayerFreight(this, [], Registry.ObjectIds.Next);

    /// <summary>The refund: the last purchases, which a merchant may take back. The port has no merchant yet, so it stays empty.</summary>
    public PlayerRefund Refund => _refund ??= new PlayerRefund(this, Registry.ObjectIds.Next);

    /// <summary>
    /// The container the client's deposit and withdraw packets move items to, set when a window opens. Null when no window is open, in which case the
    /// packets do nothing, as the reference's do.
    /// </summary>
    public Warehouse? ActiveWarehouse { get; set; }

    /// <summary>The number of places in the private warehouse: the shipped slots of the race plus the <c>whLimit</c> statistic.</summary>
    public int WarehouseLimit => (Race == Data.Race.Dwarf ? WarehouseSlotsDwarf : WarehouseSlotsNoDwarf) + (int)CalcStat(Stat.WhLim, 0, null, null);

    /// <summary>The number of places in the freight: the shipped slots plus the <c>freightLimit</c> statistic.</summary>
    public int FreightLimit => FreightSlots + (int)CalcStat(Stat.FreightLim, 0, null, null);

    /// <summary>
    /// Gives the containers the rows the store read when the character was loaded. A container that already has its items is not replaced, so a second
    /// call changes nothing.
    /// </summary>
    internal void RestoreContainers(IEnumerable<ItemInstance> warehouse, IEnumerable<ItemInstance> freight)
    {
        _warehouse ??= new PlayerWarehouse(this, warehouse, Registry.ObjectIds.Next);
        _freight ??= new PlayerFreight(this, freight, Registry.ObjectIds.Next);
    }
}
