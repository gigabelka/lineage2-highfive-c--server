#nullable enable
using L2Env.V1;

namespace L2.GameServer.Rl;

/// <summary>
/// The parts of the l2env contract the bridge answers: the actions it carries out, and the ones it refuses with a reason. The contract-coverage test reads the
/// descriptors of the proto and fails when an action is in neither place, or in both, so the contract cannot drift from the code silently. The calls are
/// covered the same way by the service, which implements each one.
/// </summary>
public static class ContractCoverage
{
    /// <summary>The actions the bridge carries out. The executor handles each of them.</summary>
    public static IReadOnlySet<AgentAction.ActionOneofCase> ImplementedActions { get; } =
        new HashSet<AgentAction.ActionOneofCase>
        {
            AgentAction.ActionOneofCase.Noop,
            AgentAction.ActionOneofCase.MoveTo,
            AgentAction.ActionOneofCase.MoveRelative,
            AgentAction.ActionOneofCase.Attack,
            AgentAction.ActionOneofCase.UseSkill,
            AgentAction.ActionOneofCase.Stop,
            AgentAction.ActionOneofCase.EquipItem,
        };

    /// <summary>
    /// The actions the bridge refuses, with the reason of the refusal. A refusal is counted in <c>actions_failed</c>. None is refused since M9a: an action the
    /// port cannot carry out is refused where it is decided, and the refusal is counted.
    /// </summary>
    public static IReadOnlyDictionary<AgentAction.ActionOneofCase, string> UnsupportedActions { get; } =
        new Dictionary<AgentAction.ActionOneofCase, string>();
}
