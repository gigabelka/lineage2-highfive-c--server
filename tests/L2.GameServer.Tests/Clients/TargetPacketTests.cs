using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Clients;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Clients;

/// <summary>
/// The bytes of the packets that tell a character what it has selected and the HP of the creature it targets, read with the layout of the reference's
/// writers: the opcode first, then the fields in the order the writer writes them, every int little-endian.
/// </summary>
public sealed class TargetPacketTests
{
    private const byte ActionFailedOpcode = 0x1F;
    private const byte StatusUpdateOpcode = 0x18;
    private const byte TargetSelectedOpcode = 0x23;
    private const byte TargetUnselectedOpcode = 0x24;
    private const byte MyTargetSelectedOpcode = 0xB9;
    private const int MaxHpAttribute = 0x0A;
    private const int CurrentHpAttribute = 0x09;

    [Fact]
    public void Action_failed_is_the_opcode_alone()
    {
        new ActionFailedPacket().Payload().Should().Equal(new byte[] { ActionFailedOpcode });
    }

    [Fact]
    public void My_target_selected_gives_the_object_the_colour_as_a_short_and_then_a_zero()
    {
        var payload = new MyTargetSelectedPacket(0x01020304, levelDifference: -3).Payload();

        payload.Should().Equal(new byte[] { MyTargetSelectedOpcode, 0x04, 0x03, 0x02, 0x01, 0xFD, 0xFF, 0x00, 0x00, 0x00, 0x00 });
    }

    [Fact]
    public void Target_selected_gives_the_selector_the_target_then_the_selector_position_and_a_zero()
    {
        new TargetSelectedPacket(1, 2, 3, 4, 5).Payload().Should().Equal(Packet(TargetSelectedOpcode, 1, 2, 3, 4, 5, 0));
    }

    [Fact]
    public void Target_unselected_gives_the_creature_its_position_and_then_a_zero()
    {
        new TargetUnselectedPacket(7, 3, 4, 5).Payload().Should().Equal(Packet(TargetUnselectedOpcode, 7, 3, 4, 5, 0));
    }

    [Fact]
    public void Status_update_gives_the_maximum_then_the_current_hp_of_the_creature()
    {
        var monster = new Npc(WorldFixture.Create().Registry, WorldFixture.NextObjectId(), "Monster", NpcFixtures.Template(20583));

        var payload = new StatusUpdatePacket(monster).Payload();

        payload.Should().Equal(Packet(StatusUpdateOpcode, monster.ObjectId, 2, MaxHpAttribute, monster.MaxHp, CurrentHpAttribute, (int)monster.CurrentHp));
    }

    /// <summary>The opcode, then each value as a little-endian int.</summary>
    private static byte[] Packet(byte opcode, params int[] values)
    {
        var bytes = new List<byte> { opcode };
        foreach (var value in values)
        {
            bytes.AddRange(BitConverter.GetBytes(value));
        }

        return bytes.ToArray();
    }
}
