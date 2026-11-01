#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/rl/ObservationBuilder.java (the flat observation of an agent: its own vitals and movement, the nearest creatures, the aggro list of a monster and the reuse of its skills) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Effects;
using L2.GameServer.Time;
using L2.GameServer.World;
using L2Env.V1;

namespace L2.GameServer.Rl;

/// <summary>
/// Turns an agent's place in the world into the observation the trainer consumes: its items and the weapon in its hand (M9a), and its vitals, place, effects,
/// neighbours, skills and the servitor, whose fields are zero while none is out.
/// </summary>
public sealed class ObservationBuilder(AgentRegistry agents, RlBridgeConfig config)
{
    /// <summary>The observation of one agent, read at the current tick.</summary>
    public AgentObservation Build(AgentState agent)
    {
        var player = agent.Player;
        var observation = new AgentObservation
        {
            AgentId = agent.ObjectId,
            Self = BuildSelf(player),
            ActionsFailed = agent.ActionsFailed,
        };

        observation.Neighbors.AddRange(BuildNeighbors(agent, player));
        observation.Skills.AddRange(BuildSkills(player));
        return observation;
    }

    private static SelfState BuildSelf(Player player)
    {
        var self = new SelfState
        {
            Hp = player.CurrentHp,
            MaxHp = player.MaxHp,
            Mp = player.CurrentMp,
            MaxMp = player.MaxMp,
            Cp = player.CurrentCp,
            MaxCp = player.MaxCp,
            X = player.X,
            Y = player.Y,
            Z = player.Z,
            Heading = player.Heading,
            TargetObjectId = player.Target?.ObjectId ?? 0,
            Dead = player.IsDead,
            Casting = player.IsCastingNow,
            Attacking = player.IsAttackingNow,
            Moving = player.IsMoving,
            Level = player.Level,
            Exp = player.Exp,
        };

        // The passive skills of the character (the penalties of the weight and the grades, the bonus of a full armour set) act on it without being effects
        // the trainer chooses, so they are left out, as the reference leaves them out of its effect list.
        var now = player.Registry.Clock.GameTicks;
        foreach (var buff in player.Effects.Effects.Where(buff => !buff.Skill.IsPassive))
        {
            self.EffectSkillIds.Add(buff.Skill.Id);
            self.Effects.Add(new EffectState { SkillId = buff.Skill.Id, RemainingMs = RemainingMs(buff, now) });
        }

        foreach (var item in player.Inventory.Items)
        {
            self.Items.Add(new ItemState
            {
                ItemId = item.ItemId,
                Count = item.Count,
                Slot = item.IsEquipped ? item.Slot : -1,
                Enchant = item.EnchantLevel,
            });
        }

        self.WeaponItemId = player.Inventory.Weapon?.ItemId ?? 0;

        // The servitor of the character, which is absent while none is out. A dead servitor is still reported, with its zero HP, until it decays.
        if (player.Summon is Servitor servitor)
        {
            self.ServitorObjectId = servitor.ObjectId;
            self.ServitorHp = servitor.CurrentHp;
            self.ServitorMaxHp = servitor.MaxHp;
            self.ServitorMp = servitor.CurrentMp;
            self.ServitorMaxMp = servitor.MaxMp;
        }

        return self;
    }

    /// <summary>
    /// The closest creatures around the agent, by distance and truncated to the budget of neighbours. The agent itself is left out.
    /// </summary>
    private List<Neighbor> BuildNeighbors(AgentState agent, Player player)
    {
        return WorldRegistry.GetVisibleObjectsInRange<Creature>(player, config.ObservationRadius)
            .Where(creature => creature.ObjectId != agent.ObjectId)
            .OrderBy(creature => creature.CalculateDistance3D(player))
            .Take(config.MaxNeighbors)
            .Select(creature => ToNeighbor(player, creature))
            .ToList();
    }

    private Neighbor ToNeighbor(Player player, Creature creature)
    {
        var target = TargetOf(creature);
        var neighbor = new Neighbor
        {
            ObjectId = creature.ObjectId,
            Kind = KindOf(creature),
            NpcId = creature is Npc npc ? npc.TemplateId : 0,
            Distance = creature.CalculateDistance3D(player),
            Dx = creature.X - player.X,
            Dy = creature.Y - player.Y,
            HpPercent = HpPercent(creature),
            Dead = creature.IsDead,
            TargetObjectId = target?.ObjectId ?? 0,
        };

        if (creature is Attackable monster)
        {
            neighbor.Stunned = creature.Effects.IsAffected(EffectFlagKind.Stunned);
            neighbor.Rooted = creature.Effects.IsAffected(EffectFlagKind.Rooted);
            foreach (var attacker in monster.AggroAttackers)
            {
                var hate = monster.GetHating(attacker);
                if (hate > 0)
                {
                    neighbor.HateList.Add(new Hate { ObjectId = attacker.ObjectId, Hate_ = hate, Damage = monster.GetDamageOf(attacker) });
                }
            }
        }

        return neighbor;
    }

    /// <summary>
    /// The skills the agent knows that are active or toggled, with the time left in their reuse delay. The skills that are only passive are left out.
    /// </summary>
    private static IEnumerable<SkillState> BuildSkills(Player player) =>
        player.KnownSkills
            .Where(skill => skill.IsActive || skill.IsToggle)
            .Select(skill => new SkillState
            {
                SkillId = skill.Id,
                RemainingReuseMs = player.SkillRemainingReuseMs(skill),
                Disabled = player.IsSkillDisabled(skill),
            });

    /// <summary>
    /// The kind of a creature, so that the trainer can tell its own agents from the other players and the monsters. A monster the bridge has no
    /// agent for is a monster; an NPC that is not a monster is an NPC.
    /// </summary>
    private string KindOf(Creature creature)
    {
        if (agents.Contains(creature.ObjectId))
        {
            return "agent";
        }

        if (creature is Player)
        {
            return "player";
        }

        return creature is Attackable ? "monster" : "npc";
    }

    /// <summary>
    /// The object a monster fights, which the AI keeps, or the target a character or an NPC selected. A monster that fights has its victim in the AI, and
    /// that is what it reports.
    /// </summary>
    private static WorldObject? TargetOf(Creature creature) =>
        creature is Attackable monster ? monster.Ai.Target ?? monster.Target : creature.Target;

    private static double HpPercent(Creature creature) =>
        creature.MaxHp > 0 ? creature.CurrentHp * 100.0 / creature.MaxHp : 0;

    /// <summary>
    /// The time an effect has left, in milliseconds. An effect with no time (a toggle) reports zero, as the reference does.
    /// </summary>
    private static int RemainingMs(BuffInfo buff, int now)
    {
        if (buff.AbnormalTime <= 0)
        {
            return 0;
        }

        var endTick = buff.PeriodStartTicks + (buff.AbnormalTime * GameTimeTaskManager.TicksPerSecond);
        return (int)Math.Max(0, (long)(endTick - now) * GameTimeTaskManager.MillisInTick);
    }
}
