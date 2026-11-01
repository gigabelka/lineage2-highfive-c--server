#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminInstance.java (the creation, the listing, the move into and the
// destruction of a dynamic instance). The reference file is GPL; only its behaviour and command names are taken, not its code. See PLAN.md, Licensing.
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Handlers;
using L2.GameServer.Instances;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// The dynamic instances: <c>//createinstance [pvp]</c>, <c>//listinstances</c>, <c>//setinstance id</c> and <c>//destroyinstance id</c>.
/// </summary>
/// <remarks>
/// The reference's <c>//createinstance &lt;id&gt; &lt;templateId&gt;</c> builds an instance from a template the datapack declares. The port has no instance templates
/// and no static instance ids, so the command takes an optional <c>pvp</c> flag, or <c>1</c> and <c>0</c>, and lets the manager allocate the next dynamic id; the
/// new instance exits at the administrator's point. The difference is recorded in <c>docs/administration.md</c>.
/// </remarks>
public sealed class AdminInstance(WorldRegistry world, IInstanceManager instances) : IAdminCommandHandler
{
    private static readonly string[] CommandNames =
    [
        "admin_setinstance",
        "admin_createinstance",
        "admin_destroyinstance",
        "admin_listinstances",
    ];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        return token.ToLowerInvariant() switch
        {
            "admin_createinstance" => Create(player, arguments),
            "admin_listinstances" => List(player),
            "admin_setinstance" => Set(player, arguments),
            "admin_destroyinstance" => Destroy(player, arguments),
            _ => false,
        };
    }

    private bool Create(Player admin, string[] arguments)
    {
        var pvp = arguments.Length > 0
            && (arguments[0].Equals("pvp", StringComparison.OrdinalIgnoreCase) || arguments[0] == "1");
        if (arguments.Length > 0 && arguments[0] is not ("0" or "1") && !arguments[0].Equals("pvp", StringComparison.OrdinalIgnoreCase)
            && !arguments[0].Equals("peace", StringComparison.OrdinalIgnoreCase))
        {
            AdminCommands.Message(admin, "Usage: //createinstance [pvp|0]");
            return false;
        }

        try
        {
            var id = instances.CreateInstance(pvp, new Location(admin.X, admin.Y, admin.Z, admin.Heading));
            AdminCommands.Message(admin, $"Instance {id} created, PvP: {(pvp ? "yes" : "no")}; its exit is this point.");
            return true;
        }
        catch (ArgumentOutOfRangeException exception)
        {
            AdminCommands.Message(admin, exception.Message);
            return false;
        }
    }

    private bool List(Player admin)
    {
        var active = world.Instances.Where(instance => instance.Id >= InstanceManager.FirstDynamicId).ToList();
        if (active.Count == 0)
        {
            AdminCommands.Message(admin, "No active instances.");
            return true;
        }

        var lines = active.Select(instance => $"Id: {instance.Id}, PvP: {(instance.Pvp ? "yes" : "no")}, players: {instance.PlayerIds.Count}");
        AdminCommands.Message(admin, string.Join("<br1>", lines));
        return true;
    }

    private bool Set(Player admin, string[] arguments)
    {
        if (arguments.Length == 0 || !int.TryParse(arguments[0], out var instanceId))
        {
            AdminCommands.Message(admin, "Usage: //setinstance <instance id>");
            return false;
        }

        if (instances.Find(instanceId) is null)
        {
            AdminCommands.Message(admin, $"Instance {instanceId} does not exist.");
            return false;
        }

        if (admin.Target is not Creature target || target.IsSummon)
        {
            AdminCommands.Message(admin, "Incorrect target; a summon moves with its master.");
            return false;
        }

        if (target is Player character)
        {
            try
            {
                character.TeleportTo(character.X, character.Y, character.Z, instanceId);
            }
            catch (ArgumentOutOfRangeException)
            {
                AdminCommands.Message(admin, "The character's point is outside the map.");
                return false;
            }

            AdminCommands.Message(character, $"An administrator moved you to instance {instanceId}.");
        }
        else if (!target.SetInstanceId(instanceId))
        {
            AdminCommands.Message(admin, "The move failed.");
            return false;
        }

        AdminCommands.Message(admin, $"Moved {target.Name} to instance {target.InstanceId}.");
        return true;
    }

    private bool Destroy(Player admin, string[] arguments)
    {
        if (arguments.Length == 0 || !int.TryParse(arguments[0], out var instanceId))
        {
            AdminCommands.Message(admin, "Usage: //destroyinstance <instance id>");
            return false;
        }

        if (!instances.DestroyInstance(instanceId))
        {
            AdminCommands.Message(admin, $"There is no dynamic instance {instanceId}.");
            return false;
        }

        AdminCommands.Message(admin, $"Instance {instanceId} destroyed.");
        return true;
    }
}
