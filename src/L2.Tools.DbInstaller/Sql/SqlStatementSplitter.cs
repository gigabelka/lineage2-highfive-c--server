using System.Text;

namespace L2.Tools.DbInstaller.Sql;

/// <summary>
/// Splits a MySQL script into statements. Semicolons inside string literals, quoted identifiers
/// and comments do not end a statement. Comments are removed from the statements they sit in.
/// </summary>
/// <remarks>
/// Recognised: single- and double-quoted strings (backslash and doubled-quote escapes),
/// backtick identifiers, <c>--</c> comments (the dashes must be followed by whitespace, as in MySQL),
/// <c>#</c> comments, and <c>/* */</c> comments. Executable comments (<c>/*!</c>) are kept, because
/// the server runs them. The schema shipped in <c>sql/</c> uses none of them.
/// </remarks>
public static class SqlStatementSplitter
{
    public static IReadOnlyList<string> Split(string script)
    {
        ArgumentNullException.ThrowIfNull(script);

        var statements = new List<string>();
        var current = new StringBuilder();
        for (var index = 0; index < script.Length; index++)
        {
            var character = script[index];
            if (character is '\'' or '"' or '`')
            {
                index = CopyQuoted(script, index, current);
            }
            else if (IsLineCommentStart(script, index) || character == '#')
            {
                index = SkipToEndOfLine(script, index);
                current.Append(' ');
            }
            else if (character == '/' && Peek(script, index + 1) == '*' && Peek(script, index + 2) != '!')
            {
                index = SkipBlockComment(script, index);
                current.Append(' ');
            }
            else if (character == ';')
            {
                AddStatement(statements, current);
            }
            else
            {
                current.Append(character);
            }
        }

        AddStatement(statements, current);
        return statements;
    }

    private static void AddStatement(List<string> statements, StringBuilder current)
    {
        var text = current.ToString().Trim();
        current.Clear();
        if (text.Length > 0)
        {
            statements.Add(text);
        }
    }

    /// <summary>Copies a quoted run, including its quotes, and returns the index of its closing quote.</summary>
    private static int CopyQuoted(string script, int start, StringBuilder output)
    {
        var quote = script[start];
        output.Append(quote);
        for (var index = start + 1; index < script.Length; index++)
        {
            var character = script[index];
            if (quote != '`' && character == '\\' && index + 1 < script.Length)
            {
                output.Append(character).Append(script[index + 1]);
                index++;
                continue;
            }

            output.Append(character);
            if (character != quote)
            {
                continue;
            }

            if (Peek(script, index + 1) == quote)
            {
                output.Append(quote);
                index++;
                continue;
            }

            return index;
        }

        throw new FormatException($"Unterminated quoted text starting at offset {start} of the script.");
    }

    private static bool IsLineCommentStart(string script, int index) =>
        script[index] == '-' && Peek(script, index + 1) == '-' && IsCommentDelimiter(Peek(script, index + 2));

    private static bool IsCommentDelimiter(char? character) =>
        character is null || char.IsWhiteSpace(character.Value) || char.IsControl(character.Value);

    private static int SkipToEndOfLine(string script, int index)
    {
        var end = script.IndexOf('\n', index);
        return end < 0 ? script.Length - 1 : end;
    }

    private static int SkipBlockComment(string script, int start)
    {
        var end = script.IndexOf("*/", start + 2, StringComparison.Ordinal);
        if (end < 0)
        {
            throw new FormatException($"Unterminated block comment starting at offset {start} of the script.");
        }

        return end + 1;
    }

    private static char? Peek(string script, int index) => index < script.Length ? script[index] : null;
}
