#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/rl/L2EnvService.java (the gRPC surface: each call runs its work on the world's thread, and an error becomes a status) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using Grpc.Core;
using L2.Commons.Scheduling;
using L2Env.V1;

namespace L2.GameServer.Rl;

/// <summary>
/// The gRPC surface of the bridge. Each call that touches the world is run on the scheduler's thread, not on the thread that received it, so the world is
/// changed by the same kind of thread as its ticks. <c>Step</c> applies its actions at once, waits for its tick, and then collects the observations; it is an
/// ordinary unary call, so the trainer sees a request and a response.
/// </summary>
/// <remarks>
/// An argument error, a missing agent's state and an unsupported request are mapped to the status the trainer can act on: an invalid argument, or an
/// unimplemented call. Anything else is an internal error, with its message.
/// </remarks>
public sealed class L2EnvService(RlBridge bridge, IScheduler scheduler, RlBridgeConfig config) : L2Env.V1.L2Env.L2EnvBase
{
    public override Task<PingResponse> Ping(PingRequest request, ServerCallContext context) => OnWorld(bridge.Ping);

    public override Task<CreateAgentResponse> CreateAgent(CreateAgentRequest request, ServerCallContext context) =>
        OnWorld(() => bridge.CreateAgent(request));

    public override Task<RemoveAgentResponse> RemoveAgent(RemoveAgentRequest request, ServerCallContext context) =>
        OnWorld(() => bridge.RemoveAgents(request.AgentIds));

    public override Task<CreateInstanceResponse> CreateInstance(CreateInstanceRequest request, ServerCallContext context) =>
        OnWorld(() => bridge.CreateInstance(request));

    public override Task<DestroyInstanceResponse> DestroyInstance(DestroyInstanceRequest request, ServerCallContext context) =>
        OnWorld(() => bridge.DestroyInstance(request));

    public override Task<SpawnNpcResponse> SpawnNpc(SpawnNpcRequest request, ServerCallContext context) =>
        OnWorld(() => bridge.SpawnNpc(request));

    public override Task<DespawnNpcResponse> DespawnNpc(DespawnNpcRequest request, ServerCallContext context) =>
        OnWorld(() => bridge.DespawnNpc(request.ObjectIds));

    public override Task<ResetResponse> Reset(ResetRequest request, ServerCallContext context) =>
        OnWorld(() => bridge.Reset(request.AgentIds, request.KeepBuffs));

    /// <summary>
    /// Applies the batch, waits the requested tick (or the configured default) while the world runs, and then answers with every observation and event.
    /// </summary>
    public override async Task<StepResponse> Step(StepRequest request, ServerCallContext context)
    {
        var tickMs = request.TickMs > 0 ? (int)request.TickMs : config.DefaultTickMs;
        await OnWorld(() =>
        {
            bridge.ApplyActions(request.Actions);
            return true;
        }).ConfigureAwait(false);
        await Task.Delay(TimeSpan.FromMilliseconds(tickMs), context.CancellationToken).ConfigureAwait(false);
        return await OnWorld(bridge.CollectStep).ConfigureAwait(false);
    }

    public override Task<StatsResponse> Stats(StatsRequest request, ServerCallContext context) => OnWorld(bridge.Stats);

    public override Task<FormPartyResponse> FormParty(FormPartyRequest request, ServerCallContext context) =>
        OnWorld(() => bridge.FormParty(request.AgentIds));

    /// <summary>Runs the work on the scheduler's thread and completes the call with its result, or with its error as a status.</summary>
    private async Task<T> OnWorld<T>(Func<T> work)
    {
        var completion = new TaskCompletionSource<T>(TaskCreationOptions.RunContinuationsAsynchronously);
        scheduler.Execute(() =>
        {
            try
            {
                completion.SetResult(work());
            }
            catch (Exception exception)
            {
                completion.SetException(exception);
            }
        });

        try
        {
            return await completion.Task.ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not RpcException)
        {
            throw ToRpc(exception);
        }
    }

    private static RpcException ToRpc(Exception exception) => exception switch
    {
        ArgumentException or InvalidOperationException => new RpcException(new Status(StatusCode.InvalidArgument, exception.Message)),
        NotSupportedException => new RpcException(new Status(StatusCode.Unimplemented, exception.Message)),
        _ => new RpcException(new Status(StatusCode.Internal, exception.Message)),
    };
}
