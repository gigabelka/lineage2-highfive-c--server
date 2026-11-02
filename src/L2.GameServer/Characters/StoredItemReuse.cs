#nullable enable
namespace L2.GameServer.Characters;

/// <summary>
/// An item reuse stamp of a character as the <c>character_item_reuse_save</c> table holds it: the item's template id, the object id of the item, the delay
/// the use started and the wall-clock time, in milliseconds since the epoch, at which the delay ends. The row of a delay that has passed is not written,
/// as the reference writes only the stamps still in force.
/// </summary>
public sealed record StoredItemReuse(int ItemId, int ItemObjectId, int ReuseDelay, long SystemTime);
