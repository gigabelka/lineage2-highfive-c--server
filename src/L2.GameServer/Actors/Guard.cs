#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/instance/Guard.java (a guard is an attackable NPC that fights what attacks it, and the characters with karma, which the port does not have yet) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Data;
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// A guard of a town. It attacks what attacks it, and it does not seek out a character: the characters it seeks are those with karma, and the port has no
/// karma yet. With <c>GuardAttackAggroMob</c> it attacks an aggressive monster it sees, as the reference's guard does.
/// </summary>
public sealed class Guard(WorldRegistry registry, int objectId, string name, NpcTemplate template)
    : Attackable(registry, objectId, name, template);
