#nullable enable
using L2.Commons.Config;

namespace L2.GameServer.Rl;

/// <summary>
/// The settings of the bridge, from <c>Custom/RlBridge.ini</c>. The file is the one the Python side reads too, so its keys and defaults are the reference's.
/// </summary>
/// <param name="Enabled">Whether the bridge starts. Off by default.</param>
/// <param name="BindAddress">The address the service listens on. Only a loopback address is accepted; the service has no authentication.</param>
/// <param name="Port">The port the service listens on.</param>
/// <param name="ObservationRadius">The radius, in units, in which the neighbours of an agent are collected.</param>
/// <param name="MaxNeighbors">The most neighbours an observation reports.</param>
/// <param name="DefaultTickMs">The length of a step, in milliseconds, when a request does not give one.</param>
/// <param name="AgentAccount">The account name the agents' characters are stored under. It is not a foreign key.</param>
/// <param name="HomeScatter">The random offset, in units, applied to an agent's home point when it is reset.</param>
public sealed record RlBridgeConfig(
    bool Enabled,
    string BindAddress,
    int Port,
    int ObservationRadius,
    int MaxNeighbors,
    int DefaultTickMs,
    string AgentAccount,
    int HomeScatter)
{
    /// <param name="bridge"><c>Custom/RlBridge.ini</c>.</param>
    public static RlBridgeConfig From(IniConfigReader bridge) => new(
        bridge.GetBool("Enabled", false),
        bridge.GetString("BindAddress", "127.0.0.1"),
        bridge.GetInt("Port", 50051),
        bridge.GetInt("ObservationRadius", 1500),
        bridge.GetInt("MaxNeighbors", 32),
        bridge.GetInt("DefaultTickMs", 200),
        bridge.GetString("AgentAccount", "rl_agents"),
        bridge.GetInt("HomeScatter", 150));
}
