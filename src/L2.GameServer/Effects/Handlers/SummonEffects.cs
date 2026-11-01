#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/skill/effects/Summon.java (the servitor that a summoning skill makes beside its caster, with the life time and the item it is given) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Documents;
using L2.GameServer.Skills;
using L2.GameServer.World;

namespace L2.GameServer.Effects;

/// <summary>
/// The Summon effect: it makes a servitor of an NPC template beside the caster, when the caster has no summon out. Its parameters are the template, the life
/// time in seconds, and the item the servitor takes from its owner at each interval. The reference's life time default is an hour, and its interval default
/// is four minutes. The reagent of the cast is not taken here: the skill spends it when the cast starts.
/// </summary>
public sealed class SummonEffect : Effect
{
    private const int DefaultLifeTimeSeconds = 3600;
    private const int DefaultConsumeIntervalSeconds = 240;

    public SummonEffect(EffectTemplate template)
        : base(template)
    {
        var parameters = template.Parameters;
        NpcId = parameters.GetInt("npcId");
        LifeTimeMs = parameters.GetInt("lifeTime", DefaultLifeTimeSeconds) * 1000;
        ConsumeItemId = parameters.GetInt("consumeItemId", 0);
        ConsumeItemCount = parameters.GetInt("consumeItemCount", 0);
        var interval = parameters.GetInt("consumeItemInterval", 0);
        ConsumeIntervalMs = (interval > 0 ? interval : DefaultConsumeIntervalSeconds) * 1000;
        ExpMultiplier = parameters.GetFloat("expMultiplier", 1);
    }

    /// <summary>The id of the NPC template of the servitor.</summary>
    public int NpcId { get; }

    /// <summary>The life time the servitor is given, in milliseconds.</summary>
    public int LifeTimeMs { get; }

    /// <summary>The item the servitor takes from its owner at each interval, or zero for none.</summary>
    public int ConsumeItemId { get; }

    /// <summary>The number of <see cref="ConsumeItemId"/> taken at each interval. Zero means the servitor takes nothing.</summary>
    public int ConsumeItemCount { get; }

    /// <summary>The time between two takings of the item, in milliseconds.</summary>
    public int ConsumeIntervalMs { get; }

    /// <summary>The share of the owner's experience from a kill that the servitor takes into account, which a party reads for the owner's share.</summary>
    public float ExpMultiplier { get; }

    /// <summary>
    /// Makes the servitor when the effector is a character that has no summon out. The servitor is put beside the character, with its vitals full, and it
    /// follows the character. A template the datapack does not hold makes nothing.
    /// </summary>
    public override void OnStart(Creature effector, Creature effected, Skill skill)
    {
        if (effector is not Player owner || owner.Summon is not null)
        {
            return;
        }

        if (owner.Registry.Npcs.Find(NpcId) is not { } template)
        {
            return;
        }

        var servitor = MakeServitor(owner.Registry, owner, template, skill.Id);
        owner.Summon = servitor;
        var (x, y, z) = Summon.PlaceNear(owner);
        servitor.SetHeading(owner.Heading);
        servitor.SpawnMe(x, y, z, owner.InstanceId);
        servitor.FollowOwner();
    }

    /// <summary>
    /// Makes a servitor of the template for an owner, with this effect's life time and item, and no place in the world. The restore of a saved servitor uses
    /// it too, and then gives the servitor the vitals and the time it was saved with.
    /// </summary>
    public Servitor MakeServitor(WorldRegistry world, Player owner, NpcTemplate template, int skillId)
    {
        var servitor = new Servitor(world, world.ObjectIds.Next(), template, owner, skillId, LifeTimeMs);
        servitor.SetItemConsumption(ConsumeItemId, ConsumeItemCount, ConsumeIntervalMs);
        servitor.SetExpMultiplier(ExpMultiplier);
        return servitor;
    }
}
