#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/security/SecondaryPasswordAuth.java (the account_gsdata rows secauth_pwd and
// secauth_wte) (GPL, Copyright (c) 2013 L2jMobius; see PLAN.md, Licensing).
// See NOTICE in the repository root.
using Dapper;
using L2.Commons.Database;

namespace L2.GameServer.Security;

/// <summary>The two rows the second password keeps for an account: its hash and its count of wrong answers.</summary>
/// <param name="Password">The Base64 SHA-1 of the password, or null when the account has set none.</param>
/// <param name="WrongAttempts">The number of wrong answers since the last success.</param>
public readonly record struct StoredSecondaryAuth(string? Password, int WrongAttempts);

/// <summary>The <c>account_gsdata</c> rows of the second password. The MySQL implementation is <see cref="MySqlSecondaryAuthStore"/>.</summary>
public interface ISecondaryAuthStore
{
    /// <summary>Reads the password and the wrong-answer count of an account.</summary>
    StoredSecondaryAuth Read(string account);

    /// <summary>Inserts the hash of a first password.</summary>
    void WritePassword(string account, string hash);

    /// <summary>Replaces the hash of an existing password.</summary>
    void UpdatePassword(string account, string hash);

    /// <summary>Stores the wrong-answer count, inserting the row when it does not exist yet.</summary>
    void WriteWrongAttempts(string account, int attempts);
}

/// <summary>
/// The <c>account_gsdata</c> table. The reference reads both rows with one <c>LIKE 'secauth_%'</c> query and writes them with an insert and an
/// upsert, which this class copies.
/// </summary>
public sealed class MySqlSecondaryAuthStore(IDbConnectionFactory connections) : ISecondaryAuthStore
{
    private const string PasswordVariable = "secauth_pwd";
    private const string WrongAttemptsVariable = "secauth_wte";

    private const string ReadSql = """
        SELECT var AS Var, value AS Value
        FROM account_gsdata
        WHERE account_name = @Account AND var LIKE 'secauth_%'
        """;

    private const string InsertPasswordSql = "INSERT INTO account_gsdata (account_name, var, value) VALUES (@Account, @Var, @Value)";

    private const string UpdatePasswordSql = "UPDATE account_gsdata SET value = @Value WHERE account_name = @Account AND var = @Var";

    private const string InsertWrongAttemptsSql = """
        INSERT INTO account_gsdata (account_name, var, value) VALUES (@Account, @Var, @Value)
        ON DUPLICATE KEY UPDATE value = @Value
        """;

    public StoredSecondaryAuth Read(string account)
    {
        using var connection = connections.Open();
        var rows = connection.Query<VariableRow>(ReadSql, new { Account = account });
        string? password = null;
        var wrongAttempts = 0;
        foreach (var row in rows)
        {
            if (row.Var == PasswordVariable)
            {
                password = row.Value;
            }
            else if (row.Var == WrongAttemptsVariable)
            {
                wrongAttempts = int.TryParse(row.Value, System.Globalization.CultureInfo.InvariantCulture, out var parsed) ? parsed : 0;
            }
        }

        return new StoredSecondaryAuth(password, wrongAttempts);
    }

    public void WritePassword(string account, string hash)
    {
        using var connection = connections.Open();
        connection.Execute(InsertPasswordSql, new { Account = account, Var = PasswordVariable, Value = hash });
    }

    public void UpdatePassword(string account, string hash)
    {
        using var connection = connections.Open();
        connection.Execute(UpdatePasswordSql, new { Account = account, Var = PasswordVariable, Value = hash });
    }

    public void WriteWrongAttempts(string account, int attempts)
    {
        using var connection = connections.Open();
        connection.Execute(
            InsertWrongAttemptsSql,
            new { Account = account, Var = WrongAttemptsVariable, Value = attempts.ToString(System.Globalization.CultureInfo.InvariantCulture) });
    }

    private sealed class VariableRow
    {
        public string Var { get; init; } = string.Empty;

        public string Value { get; init; } = string.Empty;
    }
}
