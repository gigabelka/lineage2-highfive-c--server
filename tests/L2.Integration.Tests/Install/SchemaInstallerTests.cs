using FluentAssertions;
using L2.Commons.Config;
using L2.Integration.Tests.Support;
using L2.Tools.DbInstaller.Install;
using Xunit;

namespace L2.Integration.Tests.Install;

public sealed class SchemaInstallerTests
{
    // The refusals happen before any connection, so these settings never reach a server.
    private static DatabaseSettings Unreachable(string database) =>
        new("127.0.0.1", 1, database, "root", string.Empty, 10, 2, false);

    [Fact]
    public async Task Refuses_the_reference_database_before_connecting_to_anything()
    {
        // The settings point at a port nobody listens on: the refusal must come first.
        var settings = Unreachable("l2jmobiush5");
        var options = new InstallOptions("L2JMOBIUSH5", ShippedSchema.Directory, SchemaMode.Auto, false, false);

        var act = () => new SchemaInstaller(TextWriter.Null).InstallAsync(options, settings);

        await act.Should().ThrowAsync<InstallRefusedException>().WithMessage("*reference database*");
    }

    [Fact]
    public async Task Rejects_database_names_that_could_inject_sql()
    {
        var settings = Unreachable("x");
        var options = new InstallOptions("x; DROP DATABASE y", ShippedSchema.Directory, SchemaMode.Auto, false, false);

        var act = () => new SchemaInstaller(TextWriter.Null).InstallAsync(options, settings);

        await act.Should().ThrowAsync<InstallRefusedException>();
    }

    [SkippableFact]
    public async Task Fresh_install_creates_116_tables_and_seeds_the_gameservers_row()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateEmptyAsync();

        var summary = await SchemaInstallerFixture.InstallAsync(schema.Settings, SchemaMode.Fresh);

        summary.TablesAfterInstall.Should().Be(116);
        summary.Executed.Should().Be(186, "116 CREATE TABLE, 10 CREATE INDEX, 42 data rows and 18 DROP");
        summary.MissingIndexes.Should().BeEmpty();
        (await schema.ScalarAsync("SELECT COUNT(*) FROM gameservers")).Should().Be(1);
    }

    [SkippableFact]
    public async Task Existing_mode_keeps_rows_that_a_drop_or_a_reseed_would_destroy()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await schema.ExecuteAsync("INSERT INTO item_variables (id, var, val) VALUES (999, 'probe', 'keep-me')");

        var summary = await SchemaInstallerFixture.InstallAsync(schema.Settings, SchemaMode.Existing);

        summary.SkippedDrops.Should().Be(18);
        summary.SkippedData.Should().Be(42);
        (await schema.ScalarAsync("SELECT COUNT(*) FROM item_variables WHERE var = 'probe'")).Should().Be(1);
        (await schema.ScalarAsync("SELECT COUNT(*) FROM gameservers")).Should().Be(1);
    }

    [SkippableFact]
    public async Task Existing_mode_reports_a_declared_index_it_does_not_create()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await schema.ExecuteAsync("DROP INDEX idx_createDate ON characters");

        var summary = await SchemaInstallerFixture.InstallAsync(schema.Settings, SchemaMode.Existing);

        summary.MissingIndexes.Should().ContainSingle().Which.Should().Be("characters.idx_createDate (game/characters.sql)");
        (await schema.ScalarAsync(
            "SELECT COUNT(*) FROM information_schema.statistics WHERE table_schema = DATABASE() AND index_name = 'idx_createDate'"))
            .Should().Be(0, "existing mode never alters an object that is already there");
    }

    [SkippableFact]
    public async Task Fresh_mode_refuses_a_database_that_already_has_tables()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();

        var act = () => SchemaInstallerFixture.InstallAsync(schema.Settings, SchemaMode.Fresh);

        await act.Should().ThrowAsync<InstallRefusedException>().WithMessage("*already has 116 tables*");
    }

    [SkippableFact]
    public async Task Auto_mode_picks_fresh_for_an_empty_database_and_existing_for_a_populated_one()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateEmptyAsync();

        var first = await SchemaInstallerFixture.InstallAsync(schema.Settings, SchemaMode.Auto);
        var second = await SchemaInstallerFixture.InstallAsync(schema.Settings, SchemaMode.Auto);

        first.Mode.Should().Be(SchemaMode.Fresh);
        second.Mode.Should().Be(SchemaMode.Existing);
        second.TablesAfterInstall.Should().Be(116);
    }

    [SkippableFact]
    public async Task Recreate_without_confirmation_is_refused_and_leaves_the_database_alone()
    {
        Skip.IfNot(TestServer.IsConfigured, TestServer.SkipReason);
        await using var schema = await TemporarySchema.CreateInstalledAsync();
        await schema.ExecuteAsync("INSERT INTO gameservers (server_id, hexid, host) VALUES (77, 'probe', '')");
        var options = new InstallOptions(schema.Name, ShippedSchema.Directory, SchemaMode.Auto, Recreate: true, Confirmed: false);

        var act = () => new SchemaInstaller(TextWriter.Null).InstallAsync(options, schema.Settings);

        await act.Should().ThrowAsync<InstallRefusedException>().WithMessage("*--yes*");
        (await schema.ScalarAsync("SELECT COUNT(*) FROM gameservers WHERE server_id = 77")).Should().Be(1);
    }
}
