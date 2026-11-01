#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/entity/item/type/ActionType.java (the members, in the reference's order) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.

namespace L2.GameServer.Items;

/// <summary>
/// What an item does when the client uses it, from the datapack's <c>default_action</c>. The reference has these 26 members, and the port keeps all of
/// them, so every value of the datapack has a name. An item without the attribute is <see cref="None"/>, as the reference defaults it.
/// </summary>
public enum ItemActionType
{
    Calc,
    CallSkill,
    Capsule,
    CreateMpcc,
    Dice,
    Equip,
    FishingShot,
    Harvest,
    HideName,
    KeepExp,
    NickColor,
    None,
    Peel,
    Recipe,
    Seed,
    ShowAdventurerGuideBook,
    ShowHtml,
    ShowSsqStatus,
    SkillMaintain,
    SkillReduce,
    SoulShot,
    SpiritShot,
    StartQuest,
    SummonSoulShot,
    SummonSpiritShot,
    XmasOpen,
}

/// <summary>Reads the datapack's <c>default_action</c> values, which are the reference's names.</summary>
public static class ItemActionTypes
{
    /// <summary>The action the datapack names, or <see cref="ItemActionType.None"/> for an absent value or one the port does not know.</summary>
    public static ItemActionType Parse(string? value) => value?.ToUpperInvariant() switch
    {
        "CALC" => ItemActionType.Calc,
        "CALL_SKILL" => ItemActionType.CallSkill,
        "CAPSULE" => ItemActionType.Capsule,
        "CREATE_MPCC" => ItemActionType.CreateMpcc,
        "DICE" => ItemActionType.Dice,
        "EQUIP" => ItemActionType.Equip,
        "FISHINGSHOT" => ItemActionType.FishingShot,
        "HARVEST" => ItemActionType.Harvest,
        "HIDE_NAME" => ItemActionType.HideName,
        "KEEP_EXP" => ItemActionType.KeepExp,
        "NICK_COLOR" => ItemActionType.NickColor,
        "NONE" => ItemActionType.None,
        "PEEL" => ItemActionType.Peel,
        "RECIPE" => ItemActionType.Recipe,
        "SEED" => ItemActionType.Seed,
        "SHOW_ADVENTURER_GUIDE_BOOK" => ItemActionType.ShowAdventurerGuideBook,
        "SHOW_HTML" => ItemActionType.ShowHtml,
        "SHOW_SSQ_STATUS" => ItemActionType.ShowSsqStatus,
        "SKILL_MAINTAIN" => ItemActionType.SkillMaintain,
        "SKILL_REDUCE" => ItemActionType.SkillReduce,
        "SOULSHOT" => ItemActionType.SoulShot,
        "SPIRITSHOT" => ItemActionType.SpiritShot,
        "START_QUEST" => ItemActionType.StartQuest,
        "SUMMON_SOULSHOT" => ItemActionType.SummonSoulShot,
        "SUMMON_SPIRITSHOT" => ItemActionType.SummonSpiritShot,
        "XMAS_OPEN" => ItemActionType.XmasOpen,
        _ => ItemActionType.None,
    };
}
