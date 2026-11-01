#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminLevel.java (the level added to a playable target and the level set on
// a character, with the experience of the new level and the vitals refilled) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Handlers;

namespace L2.GameServer.Administration;

/// <summary>
/// <c>//add_level n</c> adds levels to the targeted playable, a character or a summon; <c>//set_level n</c> sets a character's level and its experience to the
/// amount that level starts at, and refills its vitals. The reference's add changes the level alone, leaving the experience where it was; the port does the
/// same.
/// </summary>
public sealed class AdminLevel(GameData data) : IAdminCommandHandler
{
    private static readonly string[] CommandNames = ["admin_add_level", "admin_set_level"];

    private ExperienceTable Experience => data.Experience;

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        if (arguments.Length == 0 || !int.TryParse(arguments[0], out var value))
        {
            AdminCommands.Message(player, "Wrong number format.");
            return false;
        }

        return string.Equals(token, "admin_add_level", StringComparison.OrdinalIgnoreCase)
            ? AddLevel(player, value)
            : SetLevel(player, value);
    }

    private bool AddLevel(Player admin, int delta)
    {
        if (admin.Target is not Playable target)
        {
            AdminCommands.Message(admin, "You must target a character or a summon.");
            return false;
        }

        var level = Math.Clamp(target.Level + delta, 1, Experience.MaxLevel);
        if (level == target.Level)
        {
            AdminCommands.Message(admin, $"The level stays at {level}.");
            return true;
        }

        target.SetLevel(level);
        if (target is Player player)
        {
            player.Notifier?.SendUserInfo();
        }

        AdminCommands.Message(admin, $"{target.Name} is now level {level}.");
        return true;
    }

    private bool SetLevel(Player admin, int level)
    {
        if (admin.Target is not Player target)
        {
            AdminCommands.Message(admin, "You must target a character.");
            return false;
        }

        if (level < 1 || level > Experience.MaxLevel)
        {
            AdminCommands.Message(admin, $"You must specify a level between 1 and {Experience.MaxLevel}.");
            return false;
        }

        target.SetLevel(level);
        target.Exp = Experience.ExpForLevel(level);
        target.RefillVitals();
        target.Notifier?.SendUserInfo();
        AdminCommands.Message(admin, $"{target.Name} is now level {level}.");
        if (!ReferenceEquals(target, admin))
        {
            AdminCommands.Message(target, $"An administrator set your level to {level}.");
        }

        return true;
    }
}
