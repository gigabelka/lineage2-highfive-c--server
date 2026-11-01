using FluentAssertions;
using Grpc.Core;
using L2Env.V1;
using Xunit;

namespace L2.Integration.Tests.Bridge;

/// <summary>
/// The answers the contract promises at its edges: an unknown id is an answer of zero, not an error; a request the port cannot carry out is refused with its
/// status; and a party needs two known agents.
/// </summary>
public sealed class BridgeContractTests
{
    private const int ArenaX = 72300;
    private const int ArenaY = 81100;
    private const int ArenaZ = -3474;

    [Fact]
    public async Task Ping_reports_the_bridge_version_and_the_agents_it_holds()
    {
        await using var bridge = await BridgeHarness.StartAsync();

        var ping = await bridge.Client.PingAsync(new PingRequest { ClientTimeMs = 1 });

        ping.Version.Should().Be("1.0");
        ping.Agents.Should().Be(0);
        ping.ServerTimeMs.Should().BeGreaterThan(0);
    }

    [Fact]
    public async Task Unknown_ids_are_answered_with_zero_and_not_with_an_error()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;

        (await client.SpawnNpcAsync(new SpawnNpcRequest { NpcId = 999_999, X = ArenaX, Y = ArenaY, Z = ArenaZ })).ObjectId
            .Should().Be(0, "a template the datapack does not hold is a spawn that failed");
        (await client.DespawnNpcAsync(new DespawnNpcRequest { ObjectIds = { 123_456 } })).Removed.Should().Be(0);
        (await client.DestroyInstanceAsync(new DestroyInstanceRequest { InstanceId = 987_654 })).Destroyed.Should().Be(0);
        (await client.FormPartyAsync(new FormPartyRequest { AgentIds = { 111_111, 222_222 } })).Size.Should().Be(0, "no agent of those ids is known");
    }

    [Fact]
    public async Task A_party_needs_two_known_agents_and_an_empty_list_names_none()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var client = bridge.Client;
        var instance = await client.CreateInstanceAsync(new CreateInstanceRequest { X = ArenaX, Y = ArenaY, Z = ArenaZ });
        var first = await CreateAgentAsync(client, "Lonely", instance.InstanceId);
        var second = await CreateAgentAsync(client, "Partner", instance.InstanceId);

        (await client.FormPartyAsync(new FormPartyRequest())).Size.Should().Be(0, "an empty list is not every agent");
        (await client.FormPartyAsync(new FormPartyRequest { AgentIds = { first } })).Size.Should().Be(0, "a party of one is no party");

        var request = new FormPartyRequest();
        request.AgentIds.AddRange([first, second]);
        (await client.FormPartyAsync(request)).Size.Should().Be(2);
    }

    [Fact]
    public async Task An_agent_granted_an_item_the_datapack_does_not_hold_is_an_invalid_argument()
    {
        await using var bridge = await BridgeHarness.StartAsync();
        var request = new CreateAgentRequest { Name = "Granted", ClassId = 0, X = ArenaX, Y = ArenaY, Z = ArenaZ, Level = 1 };
        request.Items.Add(new ItemGrant { ItemId = 999_999, Count = 1 });

        var refused = await FluentActions.Awaiting(() => bridge.Client.CreateAgentAsync(request).ResponseAsync).Should().ThrowAsync<RpcException>();

        refused.Which.StatusCode.Should().Be(StatusCode.InvalidArgument, "a grant names an item that is not there, so it is refused and not dropped");
    }

    [Fact]
    public async Task An_agent_with_no_name_is_an_invalid_argument()
    {
        await using var bridge = await BridgeHarness.StartAsync();

        var refused = await FluentActions.Awaiting(() => bridge.Client.CreateAgentAsync(new CreateAgentRequest { Name = string.Empty, ClassId = 0 }).ResponseAsync).Should().ThrowAsync<RpcException>();

        refused.Which.StatusCode.Should().Be(StatusCode.InvalidArgument);
    }

    private static async Task<int> CreateAgentAsync(L2Env.V1.L2Env.L2EnvClient client, string name, int instanceId)
    {
        var agent = await client.CreateAgentAsync(new CreateAgentRequest
        {
            Name = name,
            ClassId = 0,
            X = ArenaX,
            Y = ArenaY,
            Z = ArenaZ,
            InstanceId = instanceId,
            Level = 1,
        });
        return agent.AgentId;
    }
}
