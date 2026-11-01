#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/rl/ActionExecutor.java (the translation of one action of the contract into the calls on the character) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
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
/// a peace zone, is not reported to the trainer.
/// </remarks>
public sealed class ActionExecutor(WorldRegistry world)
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

    /// <summary>Fights the target: the character walks into reach of it and strikes it until it is dead or gone.</summary>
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
        return true;
    }

    /// <summary>
    /// Casts a skill at the target, or on the character when the target is zero. The skill must be known and out of its reuse delay. A skill the port cannot
    /// cast yet (one that spends an item, until M9a) is refused.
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
        try
        {
            return SkillCastFlow.Start(player, skill, target).Refusal is null;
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
    /// The creature with the object id, when it is in the world and in the instance of the character. Anything else is not a target.
    /// </summary>
    private Creature? ResolveTarget(Player player, int objectId)
    {
        return world.FindObject(objectId) is Creature creature && creature.IsSpawned && creature.InstanceId == player.InstanceId ? creature : null;
    }
}
