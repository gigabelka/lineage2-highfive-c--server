#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/actor/Attackable.java (the hate of the attackers, the attackers of the last blows, the return to the spawn, the death drop and the corpse's decay time) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Util;
using L2.GameServer.AI;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Time;
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// An NPC that fights back: monsters, raid bosses, grand bosses and guards. It keeps a hate list of the creatures that have damaged or seen it, and its
/// intelligence (<see cref="Ai"/>) chooses the target from it. When it dies it rolls its drop, and its corpse stays until the decay time has passed.
/// </summary>
/// <remarks>
/// The attackers of the last blows are kept for the clan's help, and the spawn point is the place the monster returns to. A monster that is not spawned by
/// the sandbox has no spawn point, and does not return.
/// </remarks>
public abstract class Attackable : Npc
{
    /// <summary>The radius, in units, of the square around the corpse a dropped item lands in, as the reference's <c>RANDOM_ITEM_DROP_LIMIT</c>.</summary>
    private const int RandomItemDropLimit = 70;

    /// <summary>The height above the corpse a dropped item lands at, as the reference adds twenty.</summary>
    private const int DropHeight = 20;

    private readonly AggroList _aggro = new();
    private readonly HashSet<Creature> _attackBy = [];
    private readonly NpcDropTable _drops;

    protected Attackable(WorldRegistry registry, int objectId, string name, NpcTemplate template)
        : base(registry, objectId, name, template)
    {
        AiParameters = NpcAi.From(template);
        _drops = NpcDropTable.From(template);
        Ai = new AttackableAi(this);
        Died += OnDied;
    }

    /// <summary>The AI attributes of the template: its kind, its aggro range and its clan help range.</summary>
    public NpcAi AiParameters { get; }

    /// <summary>The intelligence that chooses what the monster does.</summary>
    public AttackableAi Ai { get; }

    /// <summary>The game tick at which the monster was spawned. A monster's clan does not answer a fight in its first seven seconds.</summary>
    public int SpawnTick { get; private set; }

    /// <summary>The point the monster was spawned at, which it returns to, or null when it was not spawned by the sandbox.</summary>
    public Location? SpawnPoint { get; private set; }

    /// <summary>The game tick at which the corpse decays, or null while the monster lives.</summary>
    public int? DecayTick { get; private set; }

    /// <summary>The creatures that have attacked the monster in its fight, so that its clan knows whom to help against.</summary>
    public IReadOnlySet<Creature> AttackBy => _attackBy;

    /// <summary>Raised once when the monster dies, with the items its roll gave, before they are given to the killer or laid on the ground.</summary>
    public event Action<Attackable, IReadOnlyList<DropEntry>>? Dropped;

    /// <summary>The hate of a creature against this monster, which the list keeps as it is seen. A creature out of sight has none.</summary>
    public long GetHating(Creature target) => _aggro.HateOf(target, this);

    /// <summary>The damage a creature has dealt to this monster in the fight, as the aggro list keeps it.</summary>
    public long GetDamageOf(Creature target) => _aggro.DamageOf(target);

    /// <summary>The creatures on the aggro list, in the order the list holds them. The bridge reports each one's hate and damage.</summary>
    public IReadOnlyList<Creature> AggroAttackers => _aggro.Attackers;

    /// <summary>
    /// Adds damage and hate for an attacker, as the reference's <c>addDamageHate</c> does. An aggro value of zero adds one hate, so that a creature that
    /// merely comes near is noticed, and the monster leaves its idle state to watch for it.
    /// </summary>
    public void AddDamageHate(Creature attacker, long damage, long aggroValue)
    {
        if (ReferenceEquals(attacker, this))
        {
            return;
        }

        _aggro.Add(attacker, damage, aggroValue == 0 ? 1 : aggroValue);
        if (Ai.Intention == Intention.Idle)
        {
            Ai.SetIntentionActive();
        }
    }

    /// <summary>The creature with the most hate, or null when none has any, or when the monster is dead.</summary>
    public Creature? GetMostHated() => IsDead ? null : _aggro.MostHated(this);

    /// <summary>Resets the hate of a creature to zero. It stays on the list, so it is seen again when it returns.</summary>
    public void StopHating(Creature target) => _aggro.StopHate(target);

    /// <summary>Whether the creature is on the hate list.</summary>
    public bool IsInAggroList(Creature creature) => _aggro.Contains(creature);

    /// <summary>Takes every creature off the hate list.</summary>
    public void ClearAggroList() => _aggro.Clear();

    /// <summary>Forgets the attackers of the fight.</summary>
    public void ClearAttackBy() => _attackBy.Clear();

    /// <summary>
    /// Sends the monster back to its spawn point, and clears its hate list, as the reference's <c>returnHome</c> does. A monster with no spawn point
    /// only clears its hate list.
    /// </summary>
    public void ReturnHome()
    {
        ClearAggroList();
        if (SpawnPoint is { } point)
        {
            Ai.GoTo(point);
        }
    }

    /// <summary>Records where and when the sandbox spawned the monster. The spawner calls it once.</summary>
    internal void MarkSpawned(Location point, int tick)
    {
        SpawnPoint = point;
        SpawnTick = tick;
    }

    /// <summary>The corpse decays at the tick. The task that decays it calls <see cref="DecayMe"/> when the tick has come.</summary>
    internal void ScheduleDecay(int tick) => DecayTick = tick;

    /// <summary>
    /// A blow reached the monster: the attacker joins the attackers of the fight, and the intelligence answers the attack, as the reference's
    /// <c>notifyActionAttacked</c> does. A dead monster does not answer.
    /// </summary>
    protected override void OnAttackedBy(Creature attacker)
    {
        if (IsDead)
        {
            return;
        }

        _attackBy.Add(attacker);
        Ai.OnAttacked(attacker);
    }

    /// <summary>When the monster dies it drops its items, its hate and its attackers are forgotten, and the corpse starts to decay.</summary>
    private void OnDied(Creature _)
    {
        ClearAggroList();
        ClearAttackBy();
        DecayTick = Registry.Clock.GameTicks + (Registry.AiSettings.CorpseSeconds * GameTimeTaskManager.TicksPerSecond);
        var drops = _drops.Roll();
        Dropped?.Invoke(this, drops);
        GiveDrops(drops);
    }

    /// <summary>
    /// Gives the rolled items to the character that killed the monster, or lays them on the ground, as the reference's <c>doItemDrop</c> does. A monster
    /// killed by no character drops nothing; the shipped <c>Rates.ini</c> turns the whole path off with <c>DisableMonsterDrops</c>. With
    /// <c>AutoLoot</c> on, a character receives the items at once; otherwise each one becomes an item on the ground near the corpse, which the character
    /// picks up by clicking it.
    /// </summary>
    private void GiveDrops(IReadOnlyList<DropEntry> drops)
    {
        var settings = Registry.ItemSettings;
        if (settings.DisableMonsterDrops || drops.Count == 0 || Registry.Items is not { } templates)
        {
            return;
        }

        var killer = LastAttacker as Player ?? (LastAttacker as Summon)?.Owner;
        if (killer is null)
        {
            return;
        }

        foreach (var drop in drops)
        {
            if (templates.Find(drop.ItemId) is not { } template)
            {
                continue;
            }

            if (ShouldAutoLoot(template, settings))
            {
                killer.ReceiveItem(template, drop.Count);
            }
            else
            {
                DropOnGround(template, drop.Count, killer.ObjectId);
            }
        }
    }

    /// <summary>
    /// Whether the item goes straight to the killer, as the reference's <c>AutoLoot</c>, <c>AutoLootRaids</c> and <c>AutoLootHerbs</c> decide it. The
    /// reference's per-item id list and its flying rule are not ported: the sandbox has no such setting and no flying creature.
    /// </summary>
    private bool ShouldAutoLoot(ItemTemplate template, ItemSettings settings) =>
        template.ExImmediateEffect ? settings.AutoLootHerbs : IsRaid ? settings.AutoLootRaids : settings.AutoLoot;

    /// <summary>
    /// Puts one item on the ground near the corpse, at a random point within <see cref="RandomItemDropLimit"/> units, as the reference's <c>dropItem</c>
    /// does. The item is spawned into the monster's instance, so an item dropped inside an instance stays there.
    /// </summary>
    private void DropOnGround(ItemTemplate template, long count, int dropperObjectId)
    {
        var x = X + Rnd.Get((RandomItemDropLimit * 2) + 1) - RandomItemDropLimit;
        var y = Y + Rnd.Get((RandomItemDropLimit * 2) + 1) - RandomItemDropLimit;
        var item = new GroundItem(Registry, Registry.ObjectIds.Next(), template, count, dropperObjectId)
        {
            DestroyTick = Registry.ItemSettings.AutoDestroyItemAfterSeconds > 0
                ? Registry.Clock.GameTicks + (Registry.ItemSettings.AutoDestroyItemAfterSeconds * GameTimeTaskManager.TicksPerSecond)
                : null,
        };

        item.SpawnMe(x, y, Z + DropHeight, InstanceId);

        // After the spawn every character has been told DropItem with the dropper; a character that comes later is told SpawnItem.
        item.DropperObjectId = 0;
    }

    protected override bool IsGroundBound => true;

    /// <summary>When the region goes inactive the monster stops where it is, as the port's region rule for attackables has always done.</summary>
    protected internal override void OnRegionActivityChanged(bool active)
    {
        base.OnRegionActivityChanged(active);
        if (!active)
        {
            StopMove();
        }
    }
}
