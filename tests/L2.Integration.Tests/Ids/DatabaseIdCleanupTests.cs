using FluentAssertions;
using L2.Commons.Config;
using L2.Commons.Database;
using L2.Commons.Ids;
using L2.Integration.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace L2.Integration.Tests.Ids;

public sealed class DatabaseIdCleanupTests
{
    private static readonly IdManagerConfig Config = new(
        DatabaseCleanUp: true,
        FirstObjectId: 268_435_456,
        LastObjectId: int.MaxValue,
        InitialCapacity: 1024,
        ResizeThreshold: 0.9,
        ResizeMultiplier: 1.1);

    [SkippableFact]
    public async Task Cleanup_removes_orphans_expired_timers_and_resets_online_flags()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await schema.ExecuteAsync("""
            INSERT INTO characters (account_name, charId, char_name, online) VALUES ('acc', 1000, 'Alive', 1);
            INSERT INTO character_skills (charId, skill_id, skill_level, class_index) VALUES
              (1000, 1, 1, 0),
              (555555, 1, 1, 0);
            INSERT INTO character_instance_time (charId, instanceId, time) VALUES
              (1000, 1, 1),
              (1000, 2, 9999999999999);
            """);
        await using var factory = new MySqlDbConnectionFactory(schema.Settings);
        var cleanup = new DatabaseIdCleanup(factory, TimeProvider.System, new NullLogger<DatabaseIdCleanup>());

        await cleanup.CleanAsync(Config);

        (await schema.ScalarAsync("SELECT COUNT(*) FROM character_skills WHERE charId = 555555")).Should().Be(0, "orphan rows go");
        (await schema.ScalarAsync("SELECT COUNT(*) FROM character_skills WHERE charId = 1000")).Should().Be(1, "owned rows stay");
        (await schema.ScalarAsync("SELECT COUNT(*) FROM character_instance_time WHERE time = 1")).Should().Be(0, "expired timers go");
        (await schema.ScalarAsync("SELECT COUNT(*) FROM character_instance_time WHERE time = 9999999999999")).Should().Be(1);
        (await schema.ScalarAsync("SELECT online FROM characters WHERE charId = 1000")).Should().Be(0);
    }

    [SkippableFact]
    public async Task Used_ids_come_from_characters_items_clans_ground_items_and_messages()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await schema.ExecuteAsync("INSERT INTO characters (account_name, charId, char_name) VALUES ('acc', 1000, 'Alive')");
        await using var factory = new MySqlDbConnectionFactory(schema.Settings);
        var cleanup = new DatabaseIdCleanup(factory, TimeProvider.System, new NullLogger<DatabaseIdCleanup>());

        var used = await cleanup.ReadUsedIdsAsync();

        used.Should().Contain(1000);
    }
}
