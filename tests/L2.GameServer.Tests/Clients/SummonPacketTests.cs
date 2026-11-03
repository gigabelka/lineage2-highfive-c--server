using System.Text;
using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Clients;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Clients;

/// <summary>
/// The bytes of a servitor as its owner sees it (<c>PetInfo</c>) and as another character sees it (<c>SummonInfo</c>), read with the layout of the
/// reference's writers: the opcode first, then the fields in the order the writer writes them, every int little-endian.
/// </summary>
public sealed class SummonPacketTests
{
    private const byte PetInfoOpcode = 0xB2;
    private const byte NpcInfoOpcode = 0x0C;
    private const int ServitorTemplateId = 14114;
    private const int NpcTypeOffset = 1000000;
    private const int ServitorSummonType = 1;
    private const int SkillId = 1111;
    private const int LifeTimeMs = 1_200_000;

    [Fact]
    public void Pet_info_gives_the_opcode_the_servitor_type_the_object_id_and_the_template_id_with_the_offset()
    {
        var servitor = SpawnedServitor(x: 100, y: 200, z: 300);

        var payload = new PetInfoPacket(servitor).Payload();

        payload[0].Should().Be(PetInfoOpcode);
        ReadInt32(payload, 1).Should().Be(ServitorSummonType);
        ReadInt32(payload, 5).Should().Be(servitor.ObjectId);
        ReadInt32(payload, 9).Should().Be(ServitorTemplateId + NpcTypeOffset);
    }

    [Fact]
    public void Pet_info_gives_the_attackable_flag_as_zero_and_then_the_position()
    {
        var servitor = SpawnedServitor(x: 100, y: 200, z: 300);

        var payload = new PetInfoPacket(servitor).Payload();

        ReadInt32(payload, 13).Should().Be(0);
        ReadInt32(payload, 17).Should().Be(100);
        ReadInt32(payload, 21).Should().Be(200);
        ReadInt32(payload, 25).Should().Be(300);
    }

    [Fact]
    public void Pet_info_names_the_owner_as_the_title_and_leaves_the_name_to_the_client()
    {
        var servitor = SpawnedServitor(x: 100, y: 200, z: 300);

        var payload = new PetInfoPacket(servitor).Payload();

        payload.AsSpan().IndexOf(Encoding.Unicode.GetBytes("Owner")).Should().BeGreaterThanOrEqualTo(0);
        payload.AsSpan().IndexOf(Encoding.Unicode.GetBytes(servitor.Name)).Should().BeLessThan(0);
    }

    [Fact]
    public void Summon_info_is_an_npc_info_for_the_servitor_with_its_own_name_and_the_owner_as_the_title()
    {
        var servitor = SpawnedServitor(x: 100, y: 200, z: 300);

        var payload = new SummonInfoPacket(servitor).Payload();

        payload[0].Should().Be(NpcInfoOpcode);
        ReadInt32(payload, 1).Should().Be(servitor.ObjectId);
        ReadInt32(payload, 5).Should().Be(ServitorTemplateId + NpcTypeOffset);
        ReadInt32(payload, 9).Should().Be(0, "a servitor is not attackable by another character, as the port has no player-versus-player");
        ReadInt32(payload, 13).Should().Be(100);
        payload.AsSpan().IndexOf(Encoding.Unicode.GetBytes(servitor.Name)).Should().BeGreaterThanOrEqualTo(0);
        payload.AsSpan().IndexOf(Encoding.Unicode.GetBytes("Owner")).Should().BeGreaterThanOrEqualTo(0);
    }

    /// <summary>A servitor of a character named Owner, spawned at the point given.</summary>
    private static Servitor SpawnedServitor(int x, int y, int z)
    {
        var registry = WorldFixture.Create().Registry;
        var owner = PlayerFixtures.Create(registry, WorldFixture.NextObjectId(), "Owner");
        var servitor = new Servitor(registry, WorldFixture.NextObjectId(), NpcFixtures.Template(ServitorTemplateId), owner, SkillId, LifeTimeMs);
        servitor.SpawnMe(x, y, z);
        return servitor;
    }

    private static int ReadInt32(byte[] payload, int offset) => BitConverter.ToInt32(payload, offset);
}
