#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/rl/RlBridge.java (the start and the stop of the gRPC service, and the rule that a failure to bind is logged and not fatal) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Net;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Server.Kestrel.Core;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Rl;

/// <summary>
/// Serves the bridge over HTTP/2 without TLS, on a loopback address. The service has no authentication, so an address that is not loopback is refused, and
/// the bridge is then disabled. A failure to bind is logged and is not fatal: a training bridge must never be the reason the server refuses to start.
/// </summary>
/// <remarks>
/// The host stops this service before the database, so that the agents are saved while the database is up, and it starts this service after the world, so that
/// the world is ready when the first call comes.
/// </remarks>
public sealed class RlBridgeServer(RlBridge bridge, L2EnvService service, RlBridgeConfig config, ILogger<RlBridgeServer> logger) : IHostedService
{
    private WebApplication? _app;
    private bool _started;

    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!config.Enabled)
        {
            logger.LogInformation("RlBridge: disabled.");
            return;
        }

        if (!IPAddress.TryParse(config.BindAddress, out var address) || !IPAddress.IsLoopback(address))
        {
            logger.LogError("RlBridge: BindAddress {Address} is not a loopback address; the bridge is disabled, because it has no authentication.", config.BindAddress);
            return;
        }

        try
        {
            var builder = WebApplication.CreateBuilder();
            builder.Logging.ClearProviders();
            builder.WebHost.ConfigureKestrel(options => options.Listen(address, config.Port, listen => listen.Protocols = HttpProtocols.Http2));
            builder.Services.AddGrpc();
            builder.Services.AddSingleton(service);
            var app = builder.Build();
            app.MapGrpcService<L2EnvService>();
            await app.StartAsync(cancellationToken).ConfigureAwait(false);
            _app = app;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "RlBridge: could not listen on {Address}:{Port}; the bridge is disabled and the server goes on.", address, config.Port);
            return;
        }

        bridge.Start();
        _started = true;
        logger.LogInformation("RlBridge: listening on {Address}:{Port}, version {Version}.", address, config.Port, RlBridge.Version);
    }

    /// <summary>
    /// Removes the agents and the monsters the bridge owns, while the world is still up, and then stops listening. A bridge that never started has nothing to remove.
    /// </summary>
    public async Task StopAsync(CancellationToken cancellationToken)
    {
        if (_started)
        {
            bridge.Shutdown();
            _started = false;
        }

        if (_app is null)
        {
            return;
        }

        await _app.StopAsync(cancellationToken).ConfigureAwait(false);
        await _app.DisposeAsync().ConfigureAwait(false);
        _app = null;
        logger.LogInformation("RlBridge: stopped.");
    }
}
