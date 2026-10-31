#nullable enable
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// The base of everything that can be affected by effects, fight, or move. Stats, effects, skills and AI are added by later
/// milestones; M3 gives the class its place in the hierarchy and its position behaviour.
/// </summary>
public abstract class Creature(WorldRegistry registry, int objectId, string name) : WorldObject(registry, objectId, name);
