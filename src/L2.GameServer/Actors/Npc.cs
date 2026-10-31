#nullable enable
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// A non-player creature in the world, identified by its template. The template (stats, skills, drops) comes from the datapack in M4;
/// until then the template id is only a number that the object keeps.
/// </summary>
public class Npc(WorldRegistry registry, int objectId, string name, int templateId) : Creature(registry, objectId, name)
{
    public int TemplateId { get; } = templateId;
}
