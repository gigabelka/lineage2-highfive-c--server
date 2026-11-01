#nullable enable
namespace L2.GameServer.Actors;

/// <summary>
/// An offer to resurrect a dead character: the creature that offered it, and the percent of the experience and the vitals the resurrection restores, which
/// the skill's power gives after the wit of the offerer. The character answers it with a packet, which is not ported yet.
/// </summary>
public sealed record ReviveRequest(Creature Reviver, double RestorePercent);
