#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/config/PlayerConfig.java (AUTO_LEARN_SKILLS) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Config;

namespace L2.GameServer.Skills;

/// <summary>
/// The settings of skill learning from <c>Player.ini</c>: whether a character that enters the world learns every skill its class tree offers, or only the
/// ones the tree gives without a trainer. The reference's <c>AutoLearnSkillsWithoutItems</c> is not read: the port does not keep the item a skill learn
/// may ask for, so the trainer skills are given without that check.
/// </summary>
/// <param name="AutoLearnSkills">Whether every skill of the class tree is learned when the character enters the world, as <c>AutoLearnSkills</c> says.</param>
public sealed record SkillLearnSettings(bool AutoLearnSkills = false)
{
    /// <summary>The settings the shipped configuration gives: <c>AutoLearnSkills = False</c>.</summary>
    public static SkillLearnSettings Shipped { get; } = new();

    /// <summary>Reads the settings from <c>Player.ini</c>. The default is the reference's.</summary>
    public static SkillLearnSettings From(IniConfigReader player) => new(player.GetBool("AutoLearnSkills", false));
}
