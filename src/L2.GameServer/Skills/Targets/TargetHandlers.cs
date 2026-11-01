#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/handler/TargetHandler.java (the table of target handlers by target type) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Skills.Targets;

/// <summary>
/// The table of the target handlers. It is built from a fixed list rather than by reflection, so a handler that is not listed cannot be used. The
/// reference has no handler for four target types (<see cref="TargetType.AreaUndead"/>, <see cref="TargetType.Corpse"/>, <see cref="TargetType.None"/>
/// and <see cref="TargetType.Undead"/>), and a skill of one of them reaches nothing.
/// </summary>
public static class TargetHandlers
{
    private static readonly Dictionary<TargetType, ITargetTypeHandler> ByType = new ITargetTypeHandler[]
    {
        new SelfTarget(),
        new OneTarget(),
        new HolyTarget(),
        new UnlockableTarget(),
        new FlagPoleTarget(),
        new PetTarget(),
        new ServitorTarget(),
        new SummonTarget(),
        new OwnerPetTarget(),
        new EnemySummonTarget(),
        new AreaSummonTarget(),
        new PartyTarget(),
        new PartyMemberTarget(),
        new PartyNotMeTarget(),
        new PartyOtherTarget(),
        new TargetPartyTarget(),
        new PartyClanTarget(),
        new CommandChannelTarget(),
        new ClanTarget(),
        new ClanMemberTarget(),
        new CorpseClanTarget(),
        new CorpseMobTarget(),
        new AuraCorpseMobTarget(),
        new AreaCorpseMobTarget(),
        new PcBodyTarget(),
        new AreaTarget(),
        new AreaFriendlyTarget(),
        new AuraTarget(),
        new AuraFriendlyTarget(),
        new BehindAreaTarget(),
        new BehindAuraTarget(),
        new FrontAreaTarget(),
        new FrontAuraTarget(),
        new GroundTarget(),
    }.ToDictionary(handler => handler.TargetType);

    /// <summary>The number of handlers in the table.</summary>
    public static int Count => ByType.Count;

    /// <summary>Every handler keyed by its target type. The handler registries of M12a register them into their table.</summary>
    public static IReadOnlyDictionary<TargetType, ITargetTypeHandler> Table => ByType;

    /// <summary>The handler of a target type, or null when the reference has none for it.</summary>
    public static ITargetTypeHandler? Find(TargetType targetType) => ByType.GetValueOrDefault(targetType);
}
