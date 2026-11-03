#nullable enable
// Reimplemented from the behaviour of L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/{RequestManorList,RequestKeyMapping,
// RequestAllFortressInfo,RequestSaveInventoryOrder}.java (GPL; see docs/licensing-rewrite.md) and ported from RequestSkillCoolTime.java (MIT,
// Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Clients;

/// <summary>
/// The requests a client makes when it enters the world and opens its windows: the manor's castles, the key bindings, the skills' cooldowns, the
/// fortresses and the order of the bag. The cooldowns and the order of the bag belong to the character, so a request for them from a client with no
/// character in the world is ignored, as the reference ignores it. The other three do not depend on the character, and the client sends them before it
/// enters the world, so they are answered in that state too.
/// </summary>
public sealed partial class GameClient
{
    /// <summary>Sends the castles of the manor window.</summary>
    internal void SendManorList()
    {
        WritePacket(new ExSendManorListPacket());
    }

    /// <summary>Sends the key bindings the server stored. The port stores none, so the reply is empty and the client keeps its own.</summary>
    internal void SendUiSettings()
    {
        WritePacket(new ExUiSettingPacket());
    }

    /// <summary>Sends the skills that are still in their reuse delay.</summary>
    internal void SendSkillCoolTime()
    {
        if (Player is { } player)
        {
            WritePacket(new SkillCoolTimePacket(player.ActiveSkillReuses()));
        }
    }

    /// <summary>Sends the fortresses of the siege window. The port has none, so the list is empty.</summary>
    internal void SendFortressInfo()
    {
        WritePacket(new ExShowFortressInfoPacket());
    }

    /// <summary>
    /// Puts the items of the bag in the order the client reports. An item that is not in the character's bag, or that is worn, keeps its place. The place
    /// is saved with the item when the character leaves the world.
    /// </summary>
    internal void SaveInventoryOrder(IReadOnlyList<(int ObjectId, int Order)> order)
    {
        Player?.Inventory.ApplyBagOrder(order);
    }
}
