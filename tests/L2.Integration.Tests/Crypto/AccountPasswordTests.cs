using FluentAssertions;
using L2.Integration.Tests.Support;
using MySqlConnector;
using Xunit;

namespace L2.Integration.Tests.Crypto;

/// <remarks>
/// Reads the <c>accounts</c> table of the C# copy, which is <c>l2jmobiush5_cs</c>, and only with SELECT. The reference
/// database <c>l2jmobiush5</c> is never touched. The stored values are hashes, so the test can check their format but not
/// their value: the value is pinned by the vectors in <c>PasswordHasherTests</c>.
/// </remarks>
public sealed class AccountPasswordTests
{
    private const string CopyDatabase = "l2jmobiush5_cs";

    [SkippableFact]
    public async Task Stored_passwords_have_the_format_the_hasher_writes()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        var rows = await ReadAccountsAsync();
        Skip.If(rows.Count == 0, "The accounts table of l2jmobiush5_cs is empty. Log in once so that an account is created, then run again.");

        foreach (var (login, password) in rows)
        {
            password.Should().HaveLength(28, $"the hash of account '{login}' is a Base64 SHA-1 digest");
            Convert.FromBase64String(password).Should().HaveCount(20, $"the decoded hash of account '{login}' is 20 bytes");
        }
    }

    private static async Task<List<(string Login, string Password)>> ReadAccountsAsync()
    {
        var builder = TestServer.ServerBuilder();
        builder.Database = CopyDatabase;
        await using var connection = new MySqlConnection(builder.ConnectionString);
        await connection.OpenAsync();

        await using (var exists = new MySqlCommand(
            "SELECT COUNT(*) FROM information_schema.SCHEMATA WHERE SCHEMA_NAME = @name", connection))
        {
            exists.Parameters.AddWithValue("@name", CopyDatabase);
            if ((long)(await exists.ExecuteScalarAsync())! == 0)
            {
                Skip.If(true, $"The schema {CopyDatabase} does not exist; install the C# copy first.");
            }
        }

        var rows = new List<(string Login, string Password)>();
        await using var command = new MySqlCommand("SELECT login, password FROM accounts", connection);
        await using var reader = await command.ExecuteReaderAsync();
        while (await reader.ReadAsync())
        {
            rows.Add((reader.GetString(0), reader.GetString(1)));
        }

        return rows;
    }
}
