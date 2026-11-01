#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/rl/ActionExecutor.java (the translation of one action of the contract into the calls on the character, the reagent top-up before a cast, and the command that sends the servitor after the same target) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Skills;
using L2.GameServer.World;
using L2Env.V1;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Rl;

/// <summary>
/// Applies one action of a step to its agent. An action is accepted or refused, and a refused one is counted in the agent's <c>actions_failed</c>. A
/// refusal is given for the cases the port can see: a dead character, a target that is missing, dead or out of the instance, a skill that is unknown or
/// in its reuse delay, a skill that cannot be cast, and an action the port does not support.
/// </summary>
/// <remarks>
/// An accepted move or attack is not a move or an attack that has started: the walk and the blows run on the ticks, and a refusal that comes later, such as
/// a peace zone, is not reported to the trainer. A servitor is not commanded by the trainer; it is sent after the target of the agent's attack or cast, as
/// the reference's bridge does, because a servitor follows its owner unless it is commanded.
/// </remarks>
public sealed class ActionExecutor(WorldRegistry world, GameData data, RlBridgeConfig config)
{
    /// <summary>Applies the action to the agent.</summary>
    /// <returns>Whether the action was accepted. A refused action is counted on the agent.</returns>
    public bool Execute(AgentState agent, AgentAction action)
    {
        var player = agent.Player;
        var accepted = action.ActionCase switch
        {
            AgentAction.ActionOneofCase.MoveTo => MoveTo(player, action.MoveTo.X, action.MoveTo.Y, action.MoveTo.Z),
            AgentAction.ActionOneofCase.MoveRelative => MoveTo(player, player.X + action.MoveRelative.Dx, player.Y + action.MoveRelative.Dy, player.Z),
            AgentAction.ActionOneofCase.Attack => AttackTarget(player, action.Attack.TargetObjectId),
            AgentAction.ActionOneofCase.UseSkill => UseSkill(player, action.UseSkill.SkillId, action.UseSkill.TargetObjectId),
            AgentAction.ActionOneofCase.Stop => StopAgent(player),
            AgentAction.ActionOneofCase.EquipItem => EquipItem(player, action.EquipItem.ItemId),
            _ => true,
        };

        if (!accepted)
        {
            agent.AddActionFailed();
        }

        return accepted;
    }

    /// <summary>
    /// Walks to a point, which gives up the attack the character had. A walk that the movement refuses (a root, a stun) is a refused action.
    /// </summary>
    private static bool MoveTo(Player player, int x, int y, int z)
    {
        if (player.IsDead)
        {
            return false;
        }

        player.Ai.SetIntentionIdle();
        return player.MoveToLocation(x, y, z);
    }

    /// <summary>Fights the target: the character walks into reach of it and strikes it until it is dead or gone. The servitor is sent after the same target.</summary>
    private bool AttackTarget(Player player, int targetObjectId)
    {
        if (player.IsDead)
        {
            return false;
        }

        var target = ResolveTarget(player, targetObjectId);
        if (target is null || target.IsDead || !(target.IsAttackable || target.IsPlayable))
        {
            return false;
        }

        player.Target = target;
        player.Ai.SetIntentionAttack(target);
        CommandServitorAttack(player, target);
        return true;
    }

    /// <summary>
    /// Casts a skill at the target, or on the character when the target is zero. The skill must be known and out of its reuse delay. The reagent of the skill
    /// is topped up before the cast, and a cast that lands sends the servitor after the target. A skill the port cannot cast yet (a channelled one) is refused.
    /// </summary>
    private bool UseSkill(Player player, int skillId, int targetObjectId)
    {
        if (player.IsDead)
        {
            return false;
        }

        var skill = player.FindSkill(skillId);
        if (skill is null || player.IsSkillDisabled(skill))
        {
            return false;
        }

        var target = targetObjectId == 0 ? player : ResolveTarget(player, targetObjectId);
        if (target is null)
        {
            return false;
        }

        player.Target = target;
        TopUpReagent(player, skill);
        try
        {
            var started = SkillCastFlow.Start(player, skill, target).Refusal is null;
            if (started)
            {
                CommandServitorAttack(player, target);
            }

            return started;
        }
        catch (NotSupportedException)
        {
            return false;
        }
    }

    /// <summary>Gives up the attack and the cast, and stops the walk. The character stands where it is and waits for the next action.</summary>
    private static bool StopAgent(Player player)
    {
        player.Ai.SetIntentionIdle();
        player.AbortAttack();
        player.AbortCast();
        player.StopMove();
        return true;
    }

    /// <summary>
    /// Puts on the first item of the template the character carries. The item must be one the character can wear; an item that is worn already is worn, as
    /// the reference answers, so the action succeeds.
    /// </summary>
    private static bool EquipItem(Player player, int itemId)
    {
        if (player.IsDead)
        {
            return false;
        }

        return player.Inventory.Items.FirstOrDefault(item => item.ItemId == itemId) is { } item && player.Inventory.Equip(item);
    }

    /// <summary>
    /// Keeps a skill's reagent in the agent's inventory, so that a cast never dies on the item check. Agents train for hours and nobody buys them supplies:
    /// the reference's mage ran out of Spirit Ore, and Summon Kat the Cat then failed after the cast had already counted as a success. The reagent is topped
    /// up right before the cast, and only for agents.
    /// </summary>
    private void TopUpReagent(Player player, Skill skill)
    {
        if (skill.ItemConsumeCount <= 0 || data.Items.Find(skill.ItemConsumeId) is not { } template)
        {
            return;
        }

        var missing = skill.ItemConsumeCount - player.Inventory.GetItemCount(skill.ItemConsumeId);
        if (missing > 0)
        {
            player.Inventory.AddItem(template, missing);
        }
    }

    /// <summary>
    /// Sends the character's servitor after what is attacking the character, or else after the monster the cast or the attack aims at. A servitor that
    /// cannot attack the target, or a character with no servitor, gets nothing.
    /// </summary>
    private void CommandServitorAttack(Player player, WorldObject? castTarget)
    {
        if (player.Summon is not { } summon)
        {
            return;
        }

        Creature? enemy = AttackerOf(player);
        if (enemy is null && castTarget is Attackable { IsDead: false } monster)
        {
            enemy = monster;
        }

        if (enemy is not null && summon.CanAttack(enemy))
        {
            summon.DoSummonAttack(enemy);
        }
    }

    /// <summary>The living monster in the observation radius that is attacking the character, if one is.</summary>
    private Attackable? AttackerOf(Player player) =>
        WorldRegistry.GetVisibleObjectsInRange<Attackable>(player, config.ObservationRadius)
            .FirstOrDefault(monster => !monster.IsDead && monster.Ai.Target == player);

    /// <summary>
    /// The creature with the object id, when it is in the world and in the instance of the character. Anything else is not a target.
    /// </summary>
    private Creature? ResolveTarget(Player player, int objectId)
    {
        return world.FindObject(objectId) is Creature creature && creature.IsSpawned && creature.InstanceId == player.InstanceId ? creature : null;
    }
}
