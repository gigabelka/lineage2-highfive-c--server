#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/model/spawn/Spawn.java (the creation of an NPC from its template at a point, and its spawn point), reduced to the on-demand spawn of the sandbox (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.World;

namespace L2.GameServer.Sandbox;

/// <summary>
/// Spawns monsters on demand, at the point an admin command or a bridge request names. The sandbox has no spawn data: nothing appears until it is asked, and
/// a monster that is spawned remembers its point, which is where it returns to. The NPC's type decides its class; the types that the port does not spawn yet
/// (the folk, the defenders and the siege guards) are refused.
/// </summary>
/// <param name="registry">The world the monsters are put into.</param>
/// <param name="templates">The NPC templates of the datapack.</param>
/// <param name="nextObjectId">The source of object ids for the monsters.</param>
public sealed class SandboxSpawner(WorldRegistry registry, NpcTemplates templates, Func<int> nextObjectId)
{
    /// <summary>
    /// Spawns an NPC of a template at a point of an instance. The monster starts its delay before it attacks what it sees, as a spawned monster does.
    /// </summary>
    /// <param name="npcId">The template's id.</param>
    /// <param name="x">The x of the spawn point.</param>
    /// <param name="y">The y of the spawn point.</param>
    /// <param name="z">The z of the spawn point.</param>
    /// <param name="instanceId">The instance the monster is spawned in. The shared world is 0.</param>
    /// <param name="heading">The heading the monster faces, in the client's units.</param>
    /// <returns>The monster, which is in the world.</returns>
    /// <exception cref="ArgumentException">The datapack has no template with the id.</exception>
    /// <exception cref="NotSupportedException">The template's type is not one the sandbox spawns yet.</exception>
    public Attackable Spawn(int npcId, int x, int y, int z, int instanceId = WorldRegistry.UniverseInstanceId, int heading = 0)
    {
        var template = templates.Find(npcId) ?? throw new ArgumentException($"There is no NPC template {npcId}.", nameof(npcId));
        var npc = Create(template, nextObjectId());
        npc.MarkSpawned(new Location(x, y, z), registry.Clock.GameTicks);
        npc.SetHeading(heading);
        npc.SpawnMe(x, y, z, instanceId);
        npc.Ai.RollGlobalAggro();
        return npc;
    }

    private Attackable Create(NpcTemplate template, int objectId) => template.Type switch
    {
        "Monster" => new Monster(registry, objectId, template.Name, template),
        "RaidBoss" => new RaidBoss(registry, objectId, template.Name, template),
        "GrandBoss" => new GrandBoss(registry, objectId, template.Name, template),
        "Guard" => new Guard(registry, objectId, template.Name, template),
        _ => throw new NotSupportedException($"The NPC type {template.Type} is not spawned by the sandbox yet."),
    };
}
