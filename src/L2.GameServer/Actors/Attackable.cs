#nullable enable
using L2.GameServer.Data;
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// An NPC that fights back: monsters, raid bosses and guards. The aggro list, the attack and the attackable AI come with M5 and M7.
/// </summary>
public abstract class Attackable(WorldRegistry registry, int objectId, string name, NpcTemplate template)
    : Npc(registry, objectId, name, template)
{
    protected override bool IsGroundBound => true;

    /// <summary>
    /// When the region goes inactive the attackable stops where it is. The reference also clears its target and aggro list and sends
    /// it back to its spawn if it drifted; the target and aggro come with M5 and M7, and the spawn with M7.
    /// </summary>
    protected internal override void OnRegionActivityChanged(bool active)
    {
        base.OnRegionActivityChanged(active);
        if (!active)
        {
            StopMove();
        }
    }
}
