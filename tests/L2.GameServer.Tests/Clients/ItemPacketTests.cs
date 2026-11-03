using FluentAssertions;
using L2.GameServer.Clients;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using L2.GameServer.World;
using Xunit;

namespace L2.GameServer.Tests.Clients;

/// <summary>
/// The bytes of the packets that show an item on the ground and its pickup, read with the layout of the reference's <c>SpawnItem</c>, <c>DropItem</c> and
/// <c>GetItem</c> writers.
/// </summary>
public sealed class ItemPacketTests
{
    private const byte SpawnItemOpcode = 0x05;
    private const byte DropItemOpcode = 0x16;
    private const byte GetItemOpcode = 0x17;
    private const int ItemId = 57;

    [Fact]
    public void Spawn_item_writes_the_item_the_point_the_stack_flag_and_the_count()
    {
        var item = SpawnedItem(stackable: true, count: 12);

        var payload = new SpawnItemPacket(item).Payload();

        payload[0].Should().Be(SpawnItemOpcode);
        BitConverter.ToInt32(payload, 1).Should().Be(item.ObjectId);
        BitConverter.ToInt32(payload, 5).Should().Be(ItemId, "the display id falls back to the item id");
        BitConverter.ToInt32(payload, 9).Should().Be(100);
        BitConverter.ToInt32(payload, 13).Should().Be(200);
        BitConverter.ToInt32(payload, 17).Should().Be(300);
        BitConverter.ToInt32(payload, 21).Should().Be(1, "the client shows the count of a stackable item");
        BitConverter.ToInt64(payload, 25).Should().Be(12);
        BitConverter.ToInt32(payload, 33).Should().Be(0);
        BitConverter.ToInt32(payload, 37).Should().Be(0);
        payload.Should().HaveCount(41);
    }

    [Fact]
    public void Spawn_item_writes_a_zero_stack_flag_for_an_item_that_does_not_stack()
    {
        var item = SpawnedItem(stackable: false, count: 1);

        var payload = new SpawnItemPacket(item).Payload();

        BitConverter.ToInt32(payload, 21).Should().Be(0);
        BitConverter.ToInt64(payload, 25).Should().Be(1);
    }

    [Fact]
    public void Drop_item_writes_the_dropper_before_the_item_and_a_one_at_the_end()
    {
        var item = SpawnedItem(stackable: false, count: 1);

        var payload = new DropItemPacket(item, dropperObjectId: 0x0A0B0C0D).Payload();

        payload[0].Should().Be(DropItemOpcode);
        BitConverter.ToInt32(payload, 1).Should().Be(0x0A0B0C0D);
        BitConverter.ToInt32(payload, 5).Should().Be(item.ObjectId);
        BitConverter.ToInt32(payload, 9).Should().Be(ItemId);
        BitConverter.ToInt32(payload, 13).Should().Be(100);
        BitConverter.ToInt32(payload, 17).Should().Be(200);
        BitConverter.ToInt32(payload, 21).Should().Be(300);
        BitConverter.ToInt32(payload, 25).Should().Be(0);
        BitConverter.ToInt64(payload, 29).Should().Be(1);
        BitConverter.ToInt32(payload, 37).Should().Be(1);
        payload.Should().HaveCount(41);
    }

    [Fact]
    public void Get_item_writes_the_character_the_item_and_the_point()
    {
        var item = SpawnedItem(stackable: false, count: 1);

        var payload = new GetItemPacket(item, playerObjectId: 0x01020304).Payload();

        payload[0].Should().Be(GetItemOpcode);
        BitConverter.ToInt32(payload, 1).Should().Be(0x01020304);
        BitConverter.ToInt32(payload, 5).Should().Be(item.ObjectId);
        BitConverter.ToInt32(payload, 9).Should().Be(100);
        BitConverter.ToInt32(payload, 13).Should().Be(200);
        BitConverter.ToInt32(payload, 17).Should().Be(300);
        payload.Should().HaveCount(21);
    }

    private static GroundItem SpawnedItem(bool stackable, long count)
    {
        var registry = WorldFixture.Create(items: TestDatapack.Shared.Items).Registry;
        var template = new ItemTemplate(ItemId, "Test item", ItemKind.EtcItem, BodyPart.None, Stackable: stackable);
        var item = new GroundItem(registry, WorldFixture.NextObjectId(), template, count, dropperObjectId: 0);
        item.SpawnMe(100, 200, 300);
        return item;
    }
}
