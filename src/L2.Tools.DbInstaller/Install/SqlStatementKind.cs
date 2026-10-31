using System.Text.RegularExpressions;

namespace L2.Tools.DbInstaller.Install;

/// <summary>What an installer statement does, decided from its leading keywords.</summary>
public enum SqlStatementKind
{
    /// <summary><c>DROP ...</c>. Destroys data, so it never runs against an existing database.</summary>
    Drop,

    /// <summary><c>INSERT</c>, <c>INSERT IGNORE</c> or <c>REPLACE</c>. Seeds data.</summary>
    Data,

    /// <summary><c>CREATE TABLE</c> or <c>CREATE INDEX</c>. Safe to re-run when the object exists.</summary>
    Create,

    /// <summary>Anything else.</summary>
    Other,
}

public static partial class SqlStatementClassifier
{
    public static SqlStatementKind Classify(string statement)
    {
        var match = Keywords().Match(statement);
        if (!match.Success)
        {
            return SqlStatementKind.Other;
        }

        return match.Groups["verb"].Value.ToUpperInvariant() switch
        {
            "DROP" => SqlStatementKind.Drop,
            "INSERT" or "REPLACE" => SqlStatementKind.Data,
            "CREATE" => SqlStatementKind.Create,
            _ => SqlStatementKind.Other,
        };
    }

    /// <summary>Reads the table and index names of a <c>CREATE [UNIQUE] INDEX</c> statement.</summary>
    public static bool TryParseIndex(string statement, out string table, out string index)
    {
        var match = IndexPattern().Match(statement);
        table = match.Success ? match.Groups["table"].Value : string.Empty;
        index = match.Success ? match.Groups["index"].Value : string.Empty;
        return match.Success;
    }

    [GeneratedRegex(@"^\s*(?<verb>[A-Za-z]+)", RegexOptions.CultureInvariant)]
    private static partial Regex Keywords();

    [GeneratedRegex(@"^\s*CREATE\s+(?:UNIQUE\s+)?INDEX\s+`?(?<index>[A-Za-z0-9_$]+)`?\s+ON\s+`?(?<table>[A-Za-z0-9_$]+)`?", RegexOptions.CultureInvariant | RegexOptions.IgnoreCase)]
    private static partial Regex IndexPattern();
}
