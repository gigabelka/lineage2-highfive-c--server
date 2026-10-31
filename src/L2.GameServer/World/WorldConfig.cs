#nullable enable
using L2.Commons.Config;

namespace L2.GameServer.World;

/// <summary>The grid options of <c>General.ini</c>.</summary>
/// <param name="GridsAlwaysOn">Keeps every region active, so no AI is ever switched off. The reference default is off.</param>
/// <param name="NeighborTurnOnTime">The delay before the neighbours of a newly active region are turned on.</param>
/// <param name="NeighborTurnOffTime">The delay before an emptied neighbourhood is turned off.</param>
public sealed record WorldConfig(bool GridsAlwaysOn, TimeSpan NeighborTurnOnTime, TimeSpan NeighborTurnOffTime)
{
    public static WorldConfig From(IniConfigReader general) => new(
        GridsAlwaysOn: general.GetBool("GridsAlwaysOn", false),
        NeighborTurnOnTime: TimeSpan.FromSeconds(general.GetInt("GridNeighborTurnOnTime", 1)),
        NeighborTurnOffTime: TimeSpan.FromSeconds(general.GetInt("GridNeighborTurnOffTime", 90)));
}
