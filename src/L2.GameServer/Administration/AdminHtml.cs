#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminHtml.java (showAdminHtml, showHtml and the missing-page text) (MIT,
// Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;

namespace L2.GameServer.Administration;

/// <summary>
/// The pages of <c>data/html/admin/</c>. The reference keeps them in a cache; the port reads the file when a command shows it, which makes
/// <c>//loadhtml</c> and <c>//html</c> the same command and a page edited on disk the next one the administrator sees.
/// </summary>
/// <param name="root">The directory of the administrative pages, <c>{DatapackRoot}/data/html/admin</c>.</param>
public sealed class AdminHtml(string root)
{
    private readonly string _root = Path.GetFullPath(root);
    private readonly string _rootWithSeparator = Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
        + Path.DirectorySeparatorChar;

    /// <summary>The directory the pages are read from.</summary>
    public string Root => _root;

    /// <summary>Shows a page in the character's window. A page that does not exist is answered with the reference's missing-page text.</summary>
    /// <exception cref="ArgumentException">The path leaves the administrative directory.</exception>
    public void Show(Player player, string path, IReadOnlyDictionary<string, string>? replacements = null)
    {
        var html = Read(path) ?? $"<html><body>My text is missing:<br>{Escape(path)}</body></html>";
        if (replacements is not null)
        {
            foreach (var (key, value) in replacements)
            {
                html = html.Replace(key, value, StringComparison.Ordinal);
            }
        }

        player.Notifier?.SendHtml(html);
    }

    /// <summary>The text of a page, or null when the file does not exist.</summary>
    /// <exception cref="ArgumentException">The path leaves the administrative directory.</exception>
    public string? Read(string path)
    {
        var file = Resolve(path);
        return File.Exists(file) ? File.ReadAllText(file) : null;
    }

    /// <summary>The full path of a page, checked to stay inside the administrative directory.</summary>
    /// <exception cref="ArgumentException">The path is rooted or leaves the directory.</exception>
    public string Resolve(string path)
    {
        var relative = path.Replace('\\', '/').TrimStart('/');
        var full = Path.GetFullPath(Path.Combine(_root, relative));
        if (!full.StartsWith(_rootWithSeparator, StringComparison.OrdinalIgnoreCase))
        {
            throw new ArgumentException($"The page '{path}' is outside {_root}.", nameof(path));
        }

        return full;
    }

    private static string Escape(string text) => text
        .Replace("&", "&amp;", StringComparison.Ordinal)
        .Replace("<", "&lt;", StringComparison.Ordinal)
        .Replace(">", "&gt;", StringComparison.Ordinal);
}
