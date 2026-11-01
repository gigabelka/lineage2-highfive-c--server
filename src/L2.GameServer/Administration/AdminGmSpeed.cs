#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminGmSpeed.java (the multiplier from 0 to 10 on the target or the
// administrator). The reference file is GPL; only its behaviour and command name are taken, not its code. See PLAN.md, Licensing.
// See NOTICE in the repository root.
using System.Globalization;
using L2.GameServer.Actors;
using L2.GameServer.Handlers;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//gmspeed value</c> sets a speed multiplier from 1 to 10 on the targeted creature, or on the administrator when it targets none. A value of zero puts the
/// multiplier back to one. The multiplier is applied on top of the run and walk speeds, and a character is sent its own info again so that the client shows it.
/// </summary>
public sealed class AdminGmSpeed : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_gmspeed"];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (_, arguments) = AdminCommands.Split(command);
        if (arguments.Length == 0
            || !double.TryParse(arguments[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
            || value is < 0 or > 10)
        {
            AdminCommands.Message(player, "Usage: //gmspeed [0...10]");
            return false;
        }

        var target = player.Target as Creature ?? player;
        target.GmSpeedMultiplier = value is > 0 and <= 10 ? value : 1;
        if (target is Player character)
        {
            character.Notifier?.SendUserInfo();
        }

        AdminCommands.Message(
            player,
            $"[{target.Name}] speed is [{(int)(value * 100)}]% fast.");
        return true;
    }
}
