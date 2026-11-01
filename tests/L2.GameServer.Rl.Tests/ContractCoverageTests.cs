using System.Reflection;
using FluentAssertions;
using L2Env.V1;
using Xunit;

namespace L2.GameServer.Rl.Tests;

/// <summary>
/// The contract coverage: every call of <c>proto/l2env.proto</c> is implemented by the service, and every action of its <c>AgentAction</c> is either carried out
/// or declared unsupported with a reason. The lists are read from the generated descriptors, so a change to the proto that the bridge does not follow fails here.
/// </summary>
public sealed class ContractCoverageTests
{
    [Fact]
    public void Every_call_of_the_contract_is_implemented_by_the_service()
    {
        var calls = L2Env.V1.L2Env.Descriptor.Methods.Select(method => method.Name).ToList();

        calls.Should().HaveCount(11, "the contract has eleven calls: Ping, CreateAgent, RemoveAgent, CreateInstance, DestroyInstance, SpawnNpc, DespawnNpc, Reset, Step, Stats and FormParty");
        foreach (var call in calls)
        {
            typeof(L2EnvService).GetMethod(call, BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly).Should().NotBeNull($"{call} is implemented by the service");
        }
    }

    [Fact]
    public void Every_action_of_the_contract_is_carried_out_or_declared_unsupported_with_a_reason()
    {
        var cases = Enum.GetValues<AgentAction.ActionOneofCase>().Where(kase => kase != AgentAction.ActionOneofCase.None).ToList();

        cases.Should().HaveCount(7, "the contract has seven action cases, which the descriptor of the oneof lists");
        foreach (var kase in cases)
        {
            var implemented = ContractCoverage.ImplementedActions.Contains(kase);
            var unsupported = ContractCoverage.UnsupportedActions.TryGetValue(kase, out var reason);
            (implemented ^ unsupported).Should().BeTrue($"{kase} is either carried out or declared unsupported, and not both");
            if (unsupported)
            {
                reason.Should().NotBeNullOrWhiteSpace($"{kase} says why it is unsupported");
            }
        }
    }

    [Fact]
    public void No_action_is_unsupported_now_that_the_item_layer_exists()
    {
        ContractCoverage.UnsupportedActions.Should().BeEmpty("M9a carries out the equip action, the last one the bridge declared unsupported");
        ContractCoverage.ImplementedActions.Should().Contain(AgentAction.ActionOneofCase.EquipItem);
    }

    [Fact]
    public void The_action_descriptor_has_the_same_cases_as_the_generated_enum()
    {
        var oneof = AgentAction.Descriptor.Oneofs.Single(oneof => oneof.Name == "action");

        oneof.Fields.Select(field => field.Name).Should().BeEquivalentTo(["noop", "move_to", "move_relative", "attack", "use_skill", "stop", "equip_item"]);
    }
}
