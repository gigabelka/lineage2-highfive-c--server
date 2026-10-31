#nullable enable
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// An NPC that fights back: monsters, raid bosses and guards. The aggro list, the attack and the attackable AI come with M5 and M7.
/// </summary>
public abstract class Attackable(WorldRegistry registry, int objectId, string name, int templateId)
    : Npc(registry, objectId, name, templateId);
