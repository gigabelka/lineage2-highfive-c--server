#nullable enable
using L2.Commons.Config;
using L2.GameServer.World;

namespace L2.GameServer.Sandbox;

/// <summary>
/// The sandbox point, from <c>Custom/Sandbox.ini</c>. A character is created here, and respawns and is moved here whatever its race (PLAN.md,
/// M3d). The point is not a loaded peace zone, so combat is not blocked there.
/// </summary>
/// <param name="StartPoint">Where a new or respawning character is placed.</param>
public sealed record SandboxConfig(Location StartPoint)
{
    /// <param name="sandbox"><c>Custom/Sandbox.ini</c>.</param>
    public static SandboxConfig From(IniConfigReader sandbox) => new(new Location(
        sandbox.GetInt("StartX", 82512),
        sandbox.GetInt("StartY", 148649),
        sandbox.GetInt("StartZ", -3495)));
}
