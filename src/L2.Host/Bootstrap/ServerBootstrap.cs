using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using MySqlConnector;
using L2.Commons.Config;
using L2.Commons.Database;
using L2.Commons.Ids;

namespace L2.Host.Bootstrap;

/// <summary>
/// The ordered start-up of the host. The order is the dependency graph: each step needs the one
/// before it. Any failure stops the host with exit code 1, because a server that cannot read its
/// database must not accept connections.
/// </summary>
internal sealed class ServerBootstrap(
    ServerConfig config,
    IDbConnectionFactory connections,
    DatabaseIdCleanup cleanup,
    ServerState state,
    IHostApplicationLifetime lifetime,
    ILoggerFactory loggerFactory,
    ILogger<ServerBootstrap> logger) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        try
        {
            // 1. Configuration is already loaded and validated by ServerConfig.Load.
            logger.LogInformation(
                "Starting role {Role} with the [{Section}] configuration sections; datapack root '{DatapackRoot}'.",
                config.Role,
                config.SectionName,
                config.DatapackRoot);
            if (config.Login is not null)
            {
                logger.LogInformation(
                    "Login packet pipeline: {Threads} executor threads, {Backlog} packets per client, drop packets {Drop} above {Threshold}.",
                    config.LoginNetwork.ResolveThreadPoolSize(Environment.ProcessorCount),
                    config.LoginNetwork.PacketBacklog,
                    config.LoginNetwork.DropPackets,
                    config.LoginNetwork.DropPacketThreshold);
            }

            // 2. The database must answer before anything else touches it.
            await CheckDatabaseAsync(cancellationToken);

            // 3. Object ids are allocated by the game half, so only it cleans up and reads the ids in use.
            if (config.Role != ServerRole.Login)
            {
                await AllocateObjectIdsAsync(cancellationToken);
            }

            logger.LogInformation("Startup complete. Waiting for Ctrl+C.");
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogCritical(exception, "Startup failed; the host is stopping.");
            Environment.ExitCode = 1;
            lifetime.StopApplication();
        }
    }

    public Task StopAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("Stopping.");
        return Task.CompletedTask;
    }

    private async Task CheckDatabaseAsync(CancellationToken cancellationToken)
    {
        var settings = config.Database;
        await using (var connection = await connections.OpenAsync(cancellationToken))
        await using (var command = new MySqlCommand("SELECT VERSION()", connection))
        {
            var version = (string?)await command.ExecuteScalarAsync(cancellationToken);
            logger.LogInformation(
                "Database '{Database}' on {Host}:{Port} is reachable; server version {Version}.",
                settings.Database,
                settings.Host,
                settings.Port,
                version);
        }

        if (!settings.TestConnections)
        {
            return;
        }

        // Opening the whole pool once proves the connection limit and the credentials before play starts.
        var opened = new List<MySqlConnection>(settings.MaximumPoolSize);
        try
        {
            for (var index = 0; index < settings.MaximumPoolSize; index++)
            {
                opened.Add(await connections.OpenAsync(cancellationToken));
            }

            logger.LogInformation("Opened {Count} pooled connections to verify the pool.", opened.Count);
        }
        finally
        {
            foreach (var connection in opened)
            {
                await connection.DisposeAsync();
            }
        }
    }

    private async Task AllocateObjectIdsAsync(CancellationToken cancellationToken)
    {
        await cleanup.CleanAsync(config.Ids, cancellationToken);
        var used = await cleanup.ReadUsedIdsAsync(cancellationToken);

        var allocator = new IdAllocator(config.Ids, used, loggerFactory.CreateLogger<IdAllocator>());
        state.ObjectIds = allocator;
        logger.LogInformation(
            "Object ids ready: {Used} of {Total} in use, {Free} free in [{First}, {Last}).",
            config.Ids.LastObjectId - config.Ids.FirstObjectId - allocator.FreeCount,
            config.Ids.LastObjectId - config.Ids.FirstObjectId,
            allocator.FreeCount,
            config.Ids.FirstObjectId,
            config.Ids.LastObjectId);
    }
}
