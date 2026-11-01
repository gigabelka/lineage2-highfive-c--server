#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminExpSp.java (the page of the experience and the SP, and the two
// commands that add and remove them) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Handlers;

namespace L2.GameServer.Administration;

/// <summary>
/// The experience and the SP of a character: <c>//add_exp_sp_to_character</c> opens the reference's page, <c>//add_exp_sp exp sp</c> adds both, and
/// <c>//remove_exp_sp exp sp</c> takes both away. A level follows the experience: adding enough raises it, removing enough lowers it.
/// </summary>
/// <remarks>
/// The reference's add calls <c>addExpAndSp</c>, which also learns the skills a new level opens when the configuration asks for it. The port's level-up
/// learning is the bridge's and the class master's, and this command only moves the level and the experience; the difference is recorded in
/// <c>docs/administration.md</c>. The SP is capped at <c>MaxSp = 2000000000</c> of <c>Player.ini</c>, as the reference caps it.
/// </remarks>
public sealed class AdminExpSp(GameData data, AdminHtml html) : IAdminCommandHandler
{
    /// <summary>The largest SP a character may hold, from <c>Player.ini</c>'s <c>MaxSp</c>.</summary>
    private const long MaxSp = 2_000_000_000;

    private static readonly string[] CommandNames =
    [
        "admin_add_exp_sp_to_character",
        "admin_add_exp_sp",
        "admin_remove_exp_sp",
    ];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        if (string.Equals(token, "admin_add_exp_sp_to_character", StringComparison.OrdinalIgnoreCase))
        {
            return ShowPage(player);
        }

        var adding = string.Equals(token, "admin_add_exp_sp", StringComparison.OrdinalIgnoreCase);
        var usage = $"Usage: //{(adding ? "add_exp_sp" : "remove_exp_sp")} <exp> <sp>";
        if (arguments.Length < 2 || !long.TryParse(arguments[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var exp)
            || !long.TryParse(arguments[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var sp) || exp < 0 || sp < 0)
        {
            AdminCommands.Message(player, usage);
            return false;
        }

        if (adminTarget(player) is not { } target)
        {
            AdminCommands.Message(player, "You must target a character.");
            return false;
        }

        if (exp != 0 || sp != 0)
        {
            Adjust(target, adding, exp, sp);
            AdminCommands.Message(
                player,
                adding
                    ? $"Added {exp} xp and {sp} sp to {target.Name}."
                    : $"Removed {exp} xp and {sp} sp from {target.Name}.");
            AdminCommands.Message(
                target,
                adding
                    ? $"An administrator gave you {exp} xp and {sp} sp."
                    : $"An administrator took {exp} xp and {sp} sp from you.");
        }

        return ShowPage(player);
    }

    /// <summary>The page of the experience and the SP of the administrator's target.</summary>
    private bool ShowPage(Player admin)
    {
        if (adminTarget(admin) is not { } target)
        {
            AdminCommands.Message(admin, "You must target a character.");
            return false;
        }

        html.Show(
            admin,
            "expsp.htm",
            new Dictionary<string, string>
            {
                ["%name%"] = target.Name,
                ["%level%"] = target.Level.ToString(CultureInfo.InvariantCulture),
                ["%xp%"] = target.Exp.ToString(CultureInfo.InvariantCulture),
                ["%sp%"] = target.Sp.ToString(CultureInfo.InvariantCulture),
                ["%class%"] = PlayerClasses.Get(target.ClassId).Name,
            });
        return true;
    }

    /// <summary>Moves the experience and the SP, and the level with them. A level never leaves the table.</summary>
    private void Adjust(Player target, bool adding, long exp, long sp)
    {
        var experience = data.Experience;
        target.Exp = adding
            ? Math.Max(0, target.Exp + exp)
            : Math.Max(0, target.Exp - exp);
        target.Sp = Math.Clamp(adding ? target.Sp + sp : target.Sp - sp, 0, MaxSp);

        var level = target.Level;
        if (adding)
        {
            while (level < experience.MaxLevel && target.Exp >= experience.ExpForLevel(level + 1))
            {
                level++;
            }
        }
        else
        {
            while (level > 1 && target.Exp < experience.ExpForLevel(level))
            {
                level--;
            }
        }

        target.SetLevel(level);
        target.Notifier?.SendUserInfo();
    }

    private static Player? adminTarget(Player admin) => admin.Target as Player;
}
