#nullable enable
using L2.Commons.Config;
using L2.GameServer.World;

namespace L2.GameServer.Sandbox;

/// <summary>
/// The sandbox point, from <c>Custom/Sandbox.ini</c>. A character is created here, and respawns and is moved here whatever its race (PLAN.md,
/// M3d). The point is not a loaded peace zone, so combat is not blocked there.
/// </summary>
/// <param name="StartPoint">Where a new or respawning character is placed.</param>
/// <param name="Radius">The radius around the start point in which the sandbox commands apply.</param>
/// <param name="SpawnRoster">The NPC templates an administrative spawn may use, or an empty list when any loaded template may be used.</param>
public sealed record SandboxConfig(Location StartPoint, int Radius = 1000, IReadOnlyList<int>? SpawnRoster = null)
{
    private static readonly IReadOnlyList<int> NoRoster = [];

    /// <summary>The templates an administrative spawn may use. The bridge is not limited by it.</summary>
    public IReadOnlyList<int> Roster => SpawnRoster ?? NoRoster;

    /// <param name="sandbox"><c>Custom/Sandbox.ini</c>.</param>
    public static SandboxConfig From(IniConfigReader sandbox) => new(
        new Location(
            sandbox.GetInt("StartX", 82512),
            sandbox.GetInt("StartY", 148649),
            sandbox.GetInt("StartZ", -3495)),
        sandbox.GetInt("SandboxRadius", 1000),
        ParseRoster(sandbox.GetString("SpawnRoster", string.Empty)));

    private static List<int> ParseRoster(string text) => text
        .Split([';', ','], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
        .Select(value => int.TryParse(value, out var id) ? id : throw new InvalidDataException($"SpawnRoster holds '{value}', which is not an NPC id."))
        .ToList();
}
