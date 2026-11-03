using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Clients;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using L2.Network.Packets;
using Xunit;

namespace L2.GameServer.Tests.Clients;

/// <summary>
/// The five requests a client makes when it enters the world (the manor's castles, the key bindings, the skills' cooldowns, the fortresses and the order
/// of the bag): that the dispatch table holds them, the bytes of the replies, and the cooldown and bag-order state behind them.
/// </summary>
public sealed class EnterWorldSetupPacketTests
{
    private const byte Extended = 0xFE;
    private const byte SkillCoolTimeOpcode = 0xC7;

    [Fact]
    public void The_dispatch_table_holds_the_five_requests_of_the_world_setup()
    {
        GameClientPackets.Standard.Should().ContainKey(0xA6);
        GameClientPackets.Extended.Keys.Should().Contain([(ushort)0x01, 0x21, 0x24, 0x3D]);
        GameClientPackets.Standard[0xA6].State.Should().Be(GameClientState.InGame);
        GameClientPackets.Extended[0x24].State.Should().Be(GameClientState.InGame);
    }

    [Fact]
    public void The_requests_that_do_not_need_a_character_are_also_read_before_the_enter_world_packet()
    {
        foreach (var opcode in new ushort[] { 0x01, 0x21, 0x3D })
        {
            GameClientPackets.Extended[opcode].State.Should().Be(GameClientState.InGame);
            GameClientPackets.Extended[opcode].AlsoIn.Should().Be(GameClientState.Entering, $"0x{opcode:X2} comes right after the character selection");
        }

        GameClientPackets.Standard[0xA6].AlsoIn.Should().BeNull("the cooldowns belong to a character in the world");
        GameClientPackets.Extended[0x24].AlsoIn.Should().BeNull("the bag order belongs to a character in the world");
    }

    [Fact]
    public void The_manor_list_names_the_nine_castles_in_lower_case_in_the_order_of_their_ids()
    {
        var payload = new ExSendManorListPacket().Payload();

        payload[0].Should().Be(Extended);
        BitConverter.ToInt16(payload, 1).Should().Be(0x22);
        BitConverter.ToInt32(payload, 3).Should().Be(9);
        BitConverter.ToInt32(payload, 7).Should().Be(1);
        System.Text.Encoding.Unicode.GetString(payload, 11, 12).Should().Be("gludio");
        BitConverter.ToInt16(payload, 23).Should().Be(0, "the name ends with a zero character");
    }

    [Fact]
    public void The_key_bindings_and_the_fortresses_are_empty_lists()
    {
        var settings = new ExUiSettingPacket().Payload();
        var fortresses = new ExShowFortressInfoPacket().Payload();

        settings.Should().Equal(Extended, 0x70, 0x00, 0, 0, 0, 0);
        fortresses.Should().Equal(Extended, 0x15, 0x00, 0, 0, 0, 0);
    }

    [Fact]
    public void The_cooldown_list_of_a_character_with_no_delay_is_empty()
    {
        var (_, player, _) = PlayerWithSkill(reuseDelay: 5000);

        var payload = new SkillCoolTimePacket(player.ActiveSkillReuses()).Payload();

        payload.Should().Equal(SkillCoolTimeOpcode, 0, 0, 0, 0);
    }

    [Fact]
    public void The_cooldown_list_names_the_skill_with_its_whole_delay_and_the_time_left_in_seconds()
    {
        var (_, player, skill) = PlayerWithSkill(reuseDelay: 5000);
        player.DisableSkill(skill, 5000);

        var payload = new SkillCoolTimePacket(player.ActiveSkillReuses()).Payload();

        payload[0].Should().Be(SkillCoolTimeOpcode);
        BitConverter.ToInt32(payload, 1).Should().Be(1);
        BitConverter.ToInt32(payload, 5).Should().Be(skill.Id);
        BitConverter.ToInt32(payload, 9).Should().Be(skill.Level);
        BitConverter.ToInt32(payload, 13).Should().Be(5);
        BitConverter.ToInt32(payload, 17).Should().Be(5);
        payload.Should().HaveCount(21);
    }

    [Fact]
    public void A_delay_that_has_passed_leaves_the_cooldown_list()
    {
        var (fixture, player, skill) = PlayerWithSkill(reuseDelay: 1500);
        player.DisableSkill(skill, 1500);
        for (var tick = 0; tick < 15; tick++)
        {
            fixture.Step();
        }

        player.ActiveSkillReuses().Should().BeEmpty();
        player.IsSkillDisabled(skill).Should().BeFalse();
    }

    [Fact]
    public void A_bag_order_is_read_up_to_the_clients_limit_and_a_truncated_one_is_refused()
    {
        var oversized = BagOrder(count: 200, entries: RequestSaveInventoryOrderPacket.Limit);
        var truncated = BagOrder(count: 3, entries: 2);

        Read(oversized).Should().BeTrue("the count is held at the limit, so the rest of the body is not read");
        Read(truncated).Should().BeFalse("a pair is missing");
    }

    private static bool Read(byte[] body)
    {
        var reader = new PacketReader(body);
        return new RequestSaveInventoryOrderPacket().Read(ref reader);
    }

    [Fact]
    public void The_bag_order_moves_the_items_of_the_bag_and_leaves_the_rest()
    {
        var template = new ItemTemplate(1, "Stone", ItemKind.EtcItem, BodyPart.None);
        var bagged = new ItemInstance(WorldFixture.NextObjectId(), template, 1, 0, ItemLocation.Inventory, 0);
        var worn = new ItemInstance(WorldFixture.NextObjectId(), template, 1, 0, ItemLocation.Paperdoll, 7);
        var inventory = new PlayerInventory([bagged, worn]);

        inventory.ApplyBagOrder([(bagged.ObjectId, 4), (worn.ObjectId, 9), (-1, 2)]);

        bagged.Slot.Should().Be(4);
        worn.Slot.Should().Be(7, "a worn item is not in the bag");
    }

    private static (WorldFixture Fixture, Player Player, L2.GameServer.Skills.Skill Skill) PlayerWithSkill(int reuseDelay)
    {
        var fixture = WorldFixture.Create();
        var player = new Player(
            fixture.Registry,
            CharacterRecords.Create(WorldFixture.NextObjectId(), "Caster"),
            PlayerFixtures.FighterTemplate,
            PlayerFixtures.LevelUps,
            new PlayerInventory([], () => WorldFixture.NextObjectId()));
        var skill = SkillFixtures.Make(SkillFixtures.Level(1204, 2, SkillFixtures.Values(("reuseDelay", reuseDelay.ToString(System.Globalization.CultureInfo.InvariantCulture)))));
        return (fixture, player, skill);
    }

    /// <summary>A bag order that claims <paramref name="count"/> entries and carries <paramref name="entries"/> of them.</summary>
    private static byte[] BagOrder(int count, int entries)
    {
        var writer = new PacketWriter();
        writer.WriteInt32(count);
        for (var index = 0; index < entries; index++)
        {
            writer.WriteInt32(100 + index);
            writer.WriteInt32(index);
        }

        return writer.Written.ToArray();
    }
}
