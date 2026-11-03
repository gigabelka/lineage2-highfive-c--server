using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Clients;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Clients;

/// <summary>
/// The bytes of the packets that show or move another object, read with the layout of the reference's writers: the opcode first, then the fields in
/// the order the writer writes them, every int little-endian.
/// </summary>
public sealed class VisibilityPacketTests
{
    private const byte DeleteObjectOpcode = 0x08;
    private const byte MoveToLocationOpcode = 0x2F;
    private const byte StopMoveOpcode = 0x47;
    private const byte NpcInfoOpcode = 0x0C;
    private const byte CharInfoOpcode = 0x31;
    private const int MonsterTemplateId = 20583;
    private const int NpcTypeOffset = 1000000;

    /// <summary>The length of the NPC info: the movement block, the weapons, the flags, the name and the title, and the trailing block.</summary>
    private const int NpcInfoLength = 210;

    [Fact]
    public void Delete_object_is_the_opcode_the_object_id_and_a_one()
    {
        var payload = new DeleteObjectPacket(0x01020304).Payload();

        payload.Should().Equal(new byte[] { DeleteObjectOpcode, 0x04, 0x03, 0x02, 0x01, 0x01, 0x00, 0x00, 0x00 });
    }

    [Fact]
    public void Move_to_location_gives_the_destination_before_the_origin_as_the_reference_does()
    {
        var monster = SpawnedMonster(x: 100, y: 200, z: 300);

        var payload = new CreatureMoveToLocationPacket(monster, 500, 600, 700).Payload();

        payload.Should().Equal(Packet(MoveToLocationOpcode, monster.ObjectId, 500, 600, 700, 100, 200, 300));
    }

    [Fact]
    public void Move_to_location_keeps_the_origin_it_was_made_with_when_the_creature_moves_on()
    {
        var monster = SpawnedMonster(x: 100, y: 200, z: 300);
        var packet = new CreatureMoveToLocationPacket(monster, 500, 600, 700);

        monster.SetXyz(150, 250, 300);

        packet.Payload().Should().Equal(Packet(MoveToLocationOpcode, monster.ObjectId, 500, 600, 700, 100, 200, 300));
    }

    [Fact]
    public void Stop_move_is_the_opcode_the_object_id_the_position_and_the_heading()
    {
        var monster = SpawnedMonster(x: 100, y: 200, z: 300);
        monster.SetHeading(0x4000);

        var payload = new CreatureStopMovePacket(monster).Payload();

        payload.Should().Equal(Packet(StopMoveOpcode, monster.ObjectId, 100, 200, 300, 0x4000));
    }

    [Fact]
    public void Npc_info_has_the_reference_length_and_writes_the_type_offset_and_the_position()
    {
        var monster = SpawnedMonster(x: 100, y: 200, z: 300);
        monster.SetHeading(7);

        var payload = new NpcInfoPacket(monster, attackable: true).Payload();

        payload.Should().HaveCount(NpcInfoLength);
        payload[0].Should().Be(NpcInfoOpcode);
        BitConverter.ToInt32(payload, 1).Should().Be(monster.ObjectId);
        BitConverter.ToInt32(payload, 5).Should().Be(MonsterTemplateId + NpcTypeOffset);
        BitConverter.ToInt32(payload, 9).Should().Be(1, "an attackable monster is shown as attackable");
        BitConverter.ToInt32(payload, 13).Should().Be(100);
        BitConverter.ToInt32(payload, 17).Should().Be(200);
        BitConverter.ToInt32(payload, 21).Should().Be(300);
        BitConverter.ToInt32(payload, 25).Should().Be(7);
    }

    [Fact]
    public void Npc_info_writes_the_collision_radius_and_height_in_both_of_its_blocks()
    {
        var monster = SpawnedMonster(x: 100, y: 200, z: 300);

        var payload = new NpcInfoPacket(monster, attackable: false).Payload();

        BitConverter.ToDouble(payload, 89).Should().Be(monster.CollisionRadius, "the movement block carries the radius at offset 89");
        BitConverter.ToDouble(payload, 97).Should().Be(monster.CollisionHeight, "and the height right after it");
        BitConverter.ToDouble(payload, 168).Should().Be(monster.CollisionRadius, "the trailing block repeats the radius");
        BitConverter.ToDouble(payload, 176).Should().Be(monster.CollisionHeight, "and the height");
        payload[9].Should().Be(0, "a monster that is not attackable is not shown as attackable");
    }

    [Fact]
    public void Npc_info_sends_the_name_and_the_title_empty_for_the_client_to_name_from_its_own_table()
    {
        var monster = SpawnedMonster(x: 100, y: 200, z: 300);

        var payload = new NpcInfoPacket(monster, attackable: true).Payload();

        // The name's NPC-string id is -1 and the name is the empty string, two zero bytes; the title follows the same way.
        BitConverter.ToInt32(payload, 122).Should().Be(-1);
        payload[126].Should().Be(0);
        payload[127].Should().Be(0);
        BitConverter.ToInt32(payload, 128).Should().Be(-1);
        payload[132].Should().Be(0);
        payload[133].Should().Be(0);
    }

    [Fact]
    public void Char_info_starts_with_the_position_the_object_id_the_name_and_the_race_gender_and_class()
    {
        var registry = WorldFixture.Create().Registry;
        var player = PlayerFixtures.Create(registry, WorldFixture.NextObjectId(), "Hero");
        player.SpawnMe(82512, 148649, -3495);

        var payload = new CharInfoPacket(player).Payload();

        payload[0].Should().Be(CharInfoOpcode);
        BitConverter.ToInt32(payload, 1).Should().Be(82512);
        BitConverter.ToInt32(payload, 5).Should().Be(148649);
        BitConverter.ToInt32(payload, 9).Should().Be(-3495);
        BitConverter.ToInt32(payload, 13).Should().Be(0, "the character rides no vehicle");
        BitConverter.ToInt32(payload, 17).Should().Be(player.ObjectId);
        System.Text.Encoding.Unicode.GetString(payload, 21, player.Name.Length * 2).Should().Be(player.Name);
        var afterName = 21 + ((player.Name.Length + 1) * 2);
        BitConverter.ToInt32(payload, afterName).Should().Be((int)player.Race);
        BitConverter.ToInt32(payload, afterName + 4).Should().Be(player.IsFemale ? 1 : 0);
        BitConverter.ToInt32(payload, afterName + 8).Should().Be(player.BaseClassId);
    }

    /// <summary>A monster spawned at a point of the universe, for the packets that read its position and its template.</summary>
    private static Npc SpawnedMonster(int x, int y, int z)
    {
        var registry = WorldFixture.Create().Registry;
        var monster = new Npc(registry, WorldFixture.NextObjectId(), "Monster", NpcFixtures.Template(MonsterTemplateId));
        monster.SpawnMe(x, y, z);
        return monster;
    }

    /// <summary>The bytes of a packet made of an opcode and little-endian ints.</summary>
    private static byte[] Packet(byte opcode, params int[] values) =>
        new[] { opcode }.Concat(values.SelectMany(value => BitConverter.GetBytes(value))).ToArray();
}
