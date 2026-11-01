#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Player.java (the active enchant item, the support item and the timestamp of
// choosing the target) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Actors;

/// <summary>
/// The enchant state of a character: the scroll it started enchanting with, the support item it chose, and whether the target has been chosen. The client
/// drives the process in three steps — <c>UseItem</c> on a scroll, the target and the support item, and <c>RequestEnchantItem</c> — and the state lives
/// between them. The reference keeps it on the player in the same way.
/// </summary>
public sealed partial class Player
{
    /// <summary>The object id that names nothing, as the reference's <c>ID_NONE</c>.</summary>
    public const int NoObject = 0;

    /// <summary>The scroll the character started enchanting with, or <see cref="NoObject"/> when it is not enchanting.</summary>
    public int ActiveEnchantItemId { get; private set; } = NoObject;

    /// <summary>The support item the character chose, or <see cref="NoObject"/> when it chose none.</summary>
    public int ActiveEnchantSupportItemId { get; private set; } = NoObject;

    /// <summary>
    /// The elemental stone the character used, which the attribute enchant applies to the item the next <c>RequestExEnchantItemAttribute</c> names, or
    /// <see cref="NoObject"/> when there is none.
    /// </summary>
    public int ActiveEnchantAttrItemId { get; private set; } = NoObject;

    /// <summary>Sets the elemental stone of the attribute enchant, or clears it.</summary>
    public void SetActiveEnchantAttrItemId(int objectId) => ActiveEnchantAttrItemId = objectId;

    /// <summary>The time the target was chosen, in milliseconds since the epoch, or zero when it has not been chosen.</summary>
    public long ActiveEnchantTimestamp { get; private set; }

    /// <summary>Whether the target was chosen and the character is ready to ask for the attempt.</summary>
    public bool IsEnchanting { get; private set; }

    /// <summary>
    /// Sets the scroll, or clears the whole state when the object id is <see cref="NoObject"/>, as the reference's setter does.
    /// </summary>
    public void SetActiveEnchantItemId(int objectId)
    {
        if (objectId == NoObject)
        {
            ActiveEnchantSupportItemId = NoObject;
            ActiveEnchantTimestamp = 0;
            IsEnchanting = false;
        }

        ActiveEnchantItemId = objectId;
    }

    /// <summary>Sets the support item the character chose, or clears it.</summary>
    public void SetActiveEnchantSupportItemId(int objectId) => ActiveEnchantSupportItemId = objectId;

    /// <summary>Marks the target as chosen, with the time it was.</summary>
    public void SetEnchanting(long timestamp)
    {
        IsEnchanting = true;
        ActiveEnchantTimestamp = timestamp;
    }
}
