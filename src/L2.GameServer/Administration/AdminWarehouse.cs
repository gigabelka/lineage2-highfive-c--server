#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/bypass/npc/{PrivateWarehouse,Freight}.java (the windows of a warehouse keeper and of the
// freight) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Characters;
using L2.GameServer.Handlers;
using L2.GameServer.Items;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//warehouse</c> opens a storage window: <c>//warehouse deposit</c> and <c>//warehouse withdraw</c> for the private warehouse,
/// <c>//warehouse freight</c> for the freight, and <c>//warehouse package</c> for the account's other characters a package may be sent to. The reference
/// opens the private warehouse, the freight and the package list from a warehouse keeper and a freight keeper NPC bypass; the sandbox has no such NPC, so
/// the administrative command is its way to the window. Once it is open, the client's own deposit, withdrawal and package packets move the items, as the
/// reference's do.
/// </summary>
public sealed class AdminWarehouse(CharacterList? characters = null) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_warehouse"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (_, arguments) = AdminCommands.Split(command);
        var kind = arguments.Length == 0 ? "deposit" : arguments[0];
        switch (kind.ToLowerInvariant())
        {
            case "deposit":
                player.ActiveWarehouse = player.Warehouse;
                player.Notifier?.SendWarehouseDepositList(
                    WarehouseWindowTypes.Private,
                    player.Inventory.Items
                        .Where(item => !item.IsEquipped && !item.Template.QuestItem && item.Template.CanBeDeposited(privateWarehouse: true))
                        .ToList());
                return true;

            case "withdraw":
                player.ActiveWarehouse = player.Warehouse;
                if (player.Warehouse.Items.Count == 0)
                {
                    AdminCommands.Message(player, "You have not deposited any items in your warehouse.");
                    return true;
                }

                player.Notifier?.SendWarehouseWithdrawalList(WarehouseWindowTypes.Private, player.Warehouse.Items);
                return true;

            case "freight":
                player.ActiveWarehouse = player.Freight;
                if (player.Freight.Items.Count == 0)
                {
                    AdminCommands.Message(player, "You have not deposited any items in your freight.");
                    return true;
                }

                player.Notifier?.SendWarehouseWithdrawalList(WarehouseWindowTypes.Freight, player.Freight.Items);
                return true;

            case "package":
            {
                var recipients = characters?.LoadOthers(player.AccountName, player.ObjectId);
                if (recipients is null)
                {
                    AdminCommands.Message(player, "The characters of the account cannot be read.");
                    return true;
                }

                if (recipients.Count == 0)
                {
                    AdminCommands.Message(player, "That character does not exist.");
                    return true;
                }

                player.Notifier?.SendPackageRecipientList(recipients.Select(record => (record.ObjectId, record.Name)).ToList());
                return true;
            }

            default:
                AdminCommands.Message(player, "Usage: //warehouse [deposit|withdraw|freight|package]");
                return false;
        }
    }
}
