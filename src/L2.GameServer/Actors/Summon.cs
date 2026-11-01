#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Summon.java (the owner, the placement beside it, the attack a summon is commanded to make, and the death and the decay of a summon) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Util;
using L2.GameServer.AI;
using L2.GameServer.Stats;
using L2.GameServer.Time;
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// A creature a player summons: a servitor, a pet or a baby pet. The summon has an owner, follows it, and is placed beside it when it appears. When it
/// dies it stays as a corpse until its decay time has passed, and then it leaves the world and the owner has no summon again.
/// </summary>
public abstract class Summon : Playable
{
    /// <summary>The distance, in units, each way from the owner's point at which a summon is placed. The reference places it within this square.</summary>
    private const int PlacementRadius = 100;

    /// <summary>
    /// Creates a summon of an owner. The summon is not in the world until it is spawned: the caller does that, and sets the owner's summon to it.
    /// </summary>
    protected Summon(WorldRegistry registry, int objectId, string name, Player owner, CreatureBaseStats baseStats, int level)
        : base(registry, objectId, name, baseStats, level)
    {
        Owner = owner;
        Ai = new SummonAi(this);
        Died += OnSummonDied;
    }

    /// <summary>The character that summoned it.</summary>
    public Player Owner { get; }

    /// <summary>The intelligence of the summon: it follows its owner, and fights the target it is commanded to.</summary>
    public SummonAi Ai { get; }

    /// <summary>The game tick at which the corpse of the summon decays, or null while the summon lives.</summary>
    public int? DecayTick { get; private set; }

    /// <summary>
    /// The point a summon is placed at beside its owner: the owner's point moved by up to a hundred units each way, as the reference's constructor places it.
    /// The port has no geodata, so the point is not checked for walls.
    /// </summary>
    public static (int X, int Y, int Z) PlaceNear(Player owner) =>
        (owner.X + Rnd.Get(-PlacementRadius, PlacementRadius), owner.Y + Rnd.Get(-PlacementRadius, PlacementRadius), owner.Z);

    /// <summary>
    /// Whether the summon may attack the target when it is commanded to. The target must be alive and in the summon's instance, and it is not the owner
    /// or the summon itself. A summon that is dead, or a target in a peace zone, is refused.
    /// </summary>
    public bool CanAttack(Creature? target) =>
        !IsDead
        && target is { IsDead: false }
        && target != this
        && target != Owner
        && target.IsSpawned
        && target.InstanceId == InstanceId
        && (target.IsAttackable || target.IsPlayable)
        && !target.IsInsidePeaceZone(this);

    /// <summary>Commands the summon to attack the target, as the reference's <c>doSummonAttack</c> does. It walks into reach and strikes until the target is gone.</summary>
    public void DoSummonAttack(Creature target)
    {
        Target = target;
        Ai.SetIntentionAttack(target);
    }

    /// <summary>Stops the attack the summon was commanded to make, and walks after the owner again.</summary>
    public void FollowOwner()
    {
        Target = null;
        Ai.SetIntentionFollow();
    }

    /// <summary>
    /// Takes the summon out of the world and off its owner, as the reference's <c>unSummon</c> does. The summon's intelligence stops, and the owner has no
    /// summon afterwards.
    /// </summary>
    internal void UnSummon()
    {
        Target = null;
        Ai.SetIntentionIdle();
        if (ReferenceEquals(Owner.Summon, this))
        {
            Owner.Summon = null;
        }

        DecayMe();
    }

    /// <summary>
    /// A summon that dies stays on the ground until its corpse decays, which takes the same time as a monster's corpse. Its intelligence stops, so that it
    /// does not fight from the ground.
    /// </summary>
    private void OnSummonDied(Creature _)
    {
        Target = null;
        Ai.SetIntentionIdle();
        DecayTick = Registry.Clock.GameTicks + (Registry.AiSettings.CorpseSeconds * GameTimeTaskManager.TicksPerSecond);
    }
}
