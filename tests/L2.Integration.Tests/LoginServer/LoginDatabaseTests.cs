using FluentAssertions;
using L2.Commons.Crypto;
using L2.Commons.Database;
using L2.Integration.Tests.Support;
using L2.LoginServer.Accounts;
using L2.LoginServer.GameServers;
using Xunit;

namespace L2.Integration.Tests.LoginServer;

/// <summary>
/// The login half's SQL against a real database: the statements of <see cref="MySqlAccountStore"/> and <see cref="MySqlGameServerStore"/>
/// run on a throwaway schema with the shipped tables. They are skipped without <c>L2_TEST_MYSQL</c>.
/// </summary>
public sealed class LoginDatabaseTests
{
    [SkippableFact]
    public async Task A_created_account_is_found_with_its_hash_and_the_default_server()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await using var factory = new MySqlDbConnectionFactory(schema.Settings);
        var store = new MySqlAccountStore(factory, TimeProvider.System);

        await store.CreateAsync("alice", PasswordHasher.Hash("secret"), "10.0.0.1", CancellationToken.None);
        var found = await store.FindAsync("alice", CancellationToken.None);

        found.Should().NotBeNull();
        found!.PasswordHash.Should().Be(PasswordHasher.Hash("secret"));
        found.AccessLevel.Should().Be(0);
        found.LastServer.Should().Be(1, "the column defaults to server 1");
    }

    [SkippableFact]
    public async Task A_temporary_ban_in_the_future_hides_the_access_level_and_one_in_the_past_does_not()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await using var factory = new MySqlDbConnectionFactory(schema.Settings);
        var store = new MySqlAccountStore(factory, TimeProvider.System);
        await store.CreateAsync("alice", PasswordHasher.Hash("secret"), "10.0.0.1", CancellationToken.None);
        var now = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds();

        await store.SetTemporaryBanAsync("alice", now + 3_600_000, CancellationToken.None);
        (await store.FindAsync("alice", CancellationToken.None))!.AccessLevel.Should().Be(-1);

        await store.SetTemporaryBanAsync("alice", now - 3_600_000, CancellationToken.None);
        (await store.FindAsync("alice", CancellationToken.None))!.AccessLevel.Should().Be(0);
    }

    [SkippableFact]
    public async Task The_address_rules_read_the_allow_and_deny_rows_of_the_account()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await using var factory = new MySqlDbConnectionFactory(schema.Settings);
        var store = new MySqlAccountStore(factory, TimeProvider.System);
        await store.CreateAsync("alice", PasswordHasher.Hash("secret"), "10.0.0.1", CancellationToken.None);
        await schema.ExecuteAsync(
            "INSERT INTO accounts_ipauth (login, ip, type) VALUES ('alice', '10.0.0.1', 'allow'), ('alice', '10.0.0.9', 'deny')");

        var rules = await store.GetAddressRulesAsync("alice", CancellationToken.None);

        rules.Allowed.Should().Equal("10.0.0.1");
        rules.Denied.Should().Equal("10.0.0.9");
        rules.Permits("10.0.0.9").Should().BeFalse();
    }

    [SkippableFact]
    public async Task A_password_changes_only_when_the_current_hash_matches()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await using var factory = new MySqlDbConnectionFactory(schema.Settings);
        var store = new MySqlAccountStore(factory, TimeProvider.System);
        var current = PasswordHasher.Hash("old");
        var replacement = PasswordHasher.Hash("new");
        await store.CreateAsync("alice", current, "10.0.0.1", CancellationToken.None);

        (await store.ChangePasswordAsync("alice", PasswordHasher.Hash("wrong"), replacement, CancellationToken.None)).Should().BeFalse();
        (await store.ChangePasswordAsync("alice", current, replacement, CancellationToken.None)).Should().BeTrue();
        (await store.FindAsync("alice", CancellationToken.None))!.PasswordHash.Should().Be(replacement);
    }

    [SkippableFact]
    public async Task The_game_server_table_loads_the_seeded_row_and_takes_a_new_one()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await using var factory = new MySqlDbConnectionFactory(schema.Settings);
        var store = new MySqlGameServerStore(factory);

        var seeded = await store.LoadAsync(CancellationToken.None);
        await store.InsertAsync(3, "-1f", "127.0.0.1", CancellationToken.None);
        var after = await store.LoadAsync(CancellationToken.None);

        seeded.Should().ContainSingle(row => row.Id == 2 && row.HexId == "-2ad66b3f483c22be097019f55c8abdf0", "the shipped schema seeds server 2");
        after.Should().Contain(row => row.Id == 3 && row.HexId == "-1f" && row.Host == "127.0.0.1");
    }
}
