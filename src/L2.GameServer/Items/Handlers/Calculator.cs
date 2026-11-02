#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/items/Calculator.java (a calculator item opens the client's calculator)
// (GNU General Public License, version 3; see NOTICE in the repository root).
using L2.GameServer.Actors;
using L2.GameServer.Handlers;

namespace L2.GameServer.Items.Handlers;

/// <summary>
/// The calculator item: using it asks the client to open the calculator, and the item is not spent. The reference refuses the item for a pet; the port's
/// handler is only ever called for a character, so there is no refusal.
/// </summary>
public sealed class Calculator : IItemHandler
{
    public IReadOnlyList<string> Keys => ["Calculator"];

    public bool OnItemUse(Player player, ItemInstance item, bool forceUse)
    {
        player.Notifier?.SendCalculator(item.ItemId);
        return true;
    }
}
