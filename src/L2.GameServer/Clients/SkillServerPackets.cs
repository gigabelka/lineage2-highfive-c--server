#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/serverpackets/SkillList.java (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Actors;
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// The skills a character knows, one entry per skill id, in the order of the id the client is shown. Each entry is the passive flag as a word, the level,
/// the id, the disabled byte and the enchant byte, as the reference writes them. The port has no clan, so no clan skill is ever disabled; the enchant byte
/// is whether the datapack holds an enchant level of the skill, which is the reference's test for a skill it may offer to enchant.
/// </summary>
internal sealed class SkillListPacket(Player player) : WritablePacket<GameClient>
{
    protected override bool Write(GameClient client, PacketWriter writer)
    {
        var skills = player.KnownSkills
            .OrderBy(skill => skill.DisplayId)
            .ThenBy(skill => skill.DisplayLevel)
            .ToList();
        writer.WriteByte(GameServerOpcodes.SkillList);
        writer.WriteInt32(skills.Count);
        foreach (var skill in skills)
        {
            writer.WriteInt32(skill.IsPassive ? 1 : 0);
            writer.WriteInt32(skill.DisplayLevel);
            writer.WriteInt32(skill.DisplayId);
            writer.WriteByte(0);
            writer.WriteByte(player.Registry.SkillTable.IsEnchantable(skill.Id) ? (byte)1 : (byte)0);
        }

        return true;
    }
}
