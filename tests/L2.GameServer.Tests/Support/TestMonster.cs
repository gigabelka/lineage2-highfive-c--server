using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.World;

namespace L2.GameServer.Tests.Support;

/// <summary>A monster built from a template, for the combat tests: an attackable NPC with the template's stats and no AI.</summary>
internal sealed class TestMonster(WorldRegistry registry, int objectId, NpcTemplate template)
    : Attackable(registry, objectId, template.Name, template);
