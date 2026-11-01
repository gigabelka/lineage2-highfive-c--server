#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/mechanics/skill/targets/TargetType.java (the target types, in the reference's order) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Documents;

namespace L2.GameServer.Skills;

/// <summary>
/// The targets a skill selects: its own creature, a single target, an area, an aura, a party, a clan, or a corpse. The target handlers of M6c resolve each one.
/// </summary>
public enum TargetType
{
    Area,
    AreaCorpseMob,
    AreaFriendly,
    AreaSummon,
    AreaUndead,
    Aura,
    AuraCorpseMob,
    AuraFriendly,
    BehindArea,
    BehindAura,
    Clan,
    ClanMember,
    CommandChannel,
    Corpse,
    CorpseClan,
    CorpseMob,
    EnemySummon,
    Flagpole,
    FrontArea,
    FrontAura,
    Ground,
    Holy,
    None,
    One,
    OwnerPet,
    Party,
    PartyClan,
    PartyMember,
    PartyNotme,
    PartyOther,
    PcBody,
    Pet,
    Self,
    Servitor,
    Summon,
    TargetParty,
    Undead,
    Unlockable,
}

/// <summary>The datapack names of the target types.</summary>
public static class TargetTypes
{
    /// <summary>The datapack names of <see cref="TargetType"/>, in the reference's order, one for each member.</summary>
    public static readonly DatapackNames<TargetType> Datapack = new(
    [
        "AREA",
        "AREA_CORPSE_MOB",
        "AREA_FRIENDLY",
        "AREA_SUMMON",
        "AREA_UNDEAD",
        "AURA",
        "AURA_CORPSE_MOB",
        "AURA_FRIENDLY",
        "BEHIND_AREA",
        "BEHIND_AURA",
        "CLAN",
        "CLAN_MEMBER",
        "COMMAND_CHANNEL",
        "CORPSE",
        "CORPSE_CLAN",
        "CORPSE_MOB",
        "ENEMY_SUMMON",
        "FLAGPOLE",
        "FRONT_AREA",
        "FRONT_AURA",
        "GROUND",
        "HOLY",
        "NONE",
        "ONE",
        "OWNER_PET",
        "PARTY",
        "PARTY_CLAN",
        "PARTY_MEMBER",
        "PARTY_NOTME",
        "PARTY_OTHER",
        "PC_BODY",
        "PET",
        "SELF",
        "SERVITOR",
        "SUMMON",
        "TARGET_PARTY",
        "UNDEAD",
        "UNLOCKABLE",
    ]);
}
