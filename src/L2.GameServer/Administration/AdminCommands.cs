#nullable enable
using L2.GameServer.Actors;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>The parsing and the replies the administrative commands share.</summary>
internal static class AdminCommands
{
    /// <summary>Splits a command line into its command and its arguments, dropping repeated and surrounding spaces.</summary>
    public static (string Command, string[] Arguments) Split(string fullCommand)
    {
        var parts = fullCommand.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        return parts.Length == 0 ? (string.Empty, []) : (parts[0], parts[1..]);
    }

    /// <summary>Shows a line of text to the character, when it has a client to show it on.</summary>
    public static void Message(Player player, string message) => player.Notifier?.SendMessage(message);

    /// <summary>The current target of the administrator, or the administrator itself when it has none.</summary>
    public static WorldObject TargetOrSelf(Player admin) => admin.Target ?? admin;

    /// <summary>The character of a name, or null when none is in the world.</summary>
    public static Player? FindPlayer(WorldRegistry world, string name) => world.FindPlayer(name);

    /// <summary>Reads three coordinates from the arguments.</summary>
    public static bool TryParseCoordinates(string[] arguments, out int x, out int y, out int z)
    {
        x = y = z = 0;
        return arguments.Length >= 3
            && int.TryParse(arguments[0], out x)
            && int.TryParse(arguments[1], out y)
            && int.TryParse(arguments[2], out z);
    }

    /// <summary>Reads a radius, which is a whole number of units.</summary>
    public static bool TryParseRadius(string text, out int radius) => int.TryParse(text, out radius) && radius >= 0;

    /// <summary>The command name without the reference's <c>admin_</c> prefix, as a message names it.</summary>
    public static string WithoutPrefix(string command) =>
        command.StartsWith("admin_", StringComparison.OrdinalIgnoreCase) ? command["admin_".Length..] : command;

    /// <summary>Escapes the three characters that would change the structure of the HTML page a command builds.</summary>
    public static string EscapeHtml(string text) => text
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal);
}
