using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Clients;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Clients;

/// <summary>
/// The bytes of the packets of a swing and of an automatic attack, read with the layout of the reference's writers: the opcode first, then the fields in
/// the order the writer writes them, every int little-endian and the count of the hits that follow as a short.
/// </summary>
public sealed class AttackPacketTests
{
    private const byte AttackOpcode = 0x33;
    private const byte AutoAttackStartOpcode = 0x25;
    private const byte AutoAttackStopOpcode = 0x26;

    [Fact]
    public void Attack_gives_the_attacker_the_hit_the_attacker_position_the_count_and_the_target_position()
    {
        var fixture = WorldFixture.Create();
        var attacker = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Attacker");
        var monster = new Npc(fixture.Registry, WorldFixture.NextObjectId(), "Monster", NpcFixtures.Template(20583));
        attacker.SpawnMe(1, 2, 3);
        monster.SpawnMe(4, 5, 6);

        var payload = new AttackPacket(attacker, monster, damage: 17, flags: 0x80).Payload();

        payload.Should().Equal(Attack(
            AttackOpcode,
            attacker.ObjectId,
            monster.ObjectId,
            damage: 17,
            flags: 0x80,
            attackerPoint: (1, 2, 3),
            targetPoint: (4, 5, 6)));
    }

    [Fact]
    public void Attack_writes_the_flags_as_one_byte_between_the_damage_and_the_attacker_position()
    {
        var fixture = WorldFixture.Create();
        var attacker = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Attacker");
        var monster = new Npc(fixture.Registry, WorldFixture.NextObjectId(), "Monster", NpcFixtures.Template(20583));

        var payload = new AttackPacket(attacker, monster, damage: 0, flags: 0xD5).Payload();

        payload.Should().HaveCount(40, "the opcode, three ints, the flags byte, four ints, the short of the hits and three ints");
        payload[13].Should().Be(0xD5, "the flags follow the opcode, the attacker id, the target id and the damage");
    }

    [Fact]
    public void Auto_attack_start_gives_the_opcode_and_the_creature()
    {
        new AutoAttackStartPacket(0x01020304).Payload().Should().Equal([AutoAttackStartOpcode, .. BitConverter.GetBytes(0x01020304)]);
    }

    [Fact]
    public void Auto_attack_stop_gives_the_opcode_and_the_creature()
    {
        new AutoAttackStopPacket(0x0A0B0C0D).Payload().Should().Equal([AutoAttackStopOpcode, .. BitConverter.GetBytes(0x0A0B0C0D)]);
    }

    /// <summary>The opcode, the ids and the damage as ints, the flags as a byte, the attacker's point, the short of the hits and the target's point.</summary>
    private static byte[] Attack(byte opcode, int attacker, int target, int damage, int flags, (int X, int Y, int Z) attackerPoint, (int X, int Y, int Z) targetPoint)
    {
        var bytes = new List<byte> { opcode };
        foreach (var value in new[] { attacker, target, damage })
        {
            bytes.AddRange(BitConverter.GetBytes(value));
        }

        bytes.Add((byte)flags);
        foreach (var value in new[] { attackerPoint.X, attackerPoint.Y, attackerPoint.Z })
        {
            bytes.AddRange(BitConverter.GetBytes(value));
        }

        bytes.AddRange(BitConverter.GetBytes((short)0));
        foreach (var value in new[] { targetPoint.X, targetPoint.Y, targetPoint.Z })
        {
            bytes.AddRange(BitConverter.GetBytes(value));
        }

        return bytes.ToArray();
    }
}
