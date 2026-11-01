using FluentAssertions;
using L2.GameServer.Characters;
using L2.GameServer.Items;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Administration;

/// <summary>The item commands of the sandbox session: item creation and the per-slot enchant.</summary>
public sealed class AdminItemCommandsTests
{
    [Fact]
    public void Create_item_adds_the_item_and_sends_the_item_list()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();

        fixture.Run(admin, "admin_create_item 2369 1").Should().BeTrue();

        var item = admin.Inventory.Items.Should().ContainSingle().Which;
        item.ItemId.Should().Be(2369);
        item.Count.Should().Be(1);
        notifier.ItemsSent.Should().Be(1);
    }

    [Fact]
    public void Create_item_refuses_more_than_ten_of_a_non_stackable_item()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();

        fixture.Run(admin, "admin_create_item 2369 11").Should().BeFalse();

        admin.Inventory.Items.Should().BeEmpty();
        notifier.Messages.Should().ContainSingle().Which.Should().Contain("does not stack");
    }

    [Fact]
    public void Create_item_refuses_an_item_the_datapack_does_not_have()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();

        fixture.Run(admin, "admin_create_item 999999 1").Should().BeFalse();

        notifier.Messages.Should().ContainSingle().Which.Should().Contain("does not exist");
    }

    [Fact]
    public void Itemcreate_shows_the_item_creation_page()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();

        fixture.Run(admin, "admin_itemcreate").Should().BeTrue();

        notifier.Pages.Should().ContainSingle().Which.Should().Contain("Item Creation Menu");
    }

    [Fact]
    public void Setew_changes_the_enchant_of_the_worn_weapon_and_refreshes_the_client()
    {
        using var fixture = AdminFixture.Create();
        var sword = new ItemInstance(
            9001,
            new ItemTemplate(2369, "Squire's Sword", ItemKind.Weapon, BodyPart.RHand),
            1,
            0,
            ItemLocation.Paperdoll,
            Paperdoll.RightHand);
        var player = PlayerFixtures.CreateWearing(fixture.World.Registry, WorldFixture.NextObjectId(), "Admin", sword);
        player.AccessLevel = 100;
        var notifier = new RecordingNotifier();
        player.Notifier = notifier;
        player.SpawnMe(0, 0, 0);

        fixture.Run(player, "admin_setew 12").Should().BeTrue();

        sword.EnchantLevel.Should().Be(12);
        notifier.ItemsSent.Should().Be(1);
        notifier.UserInfosSent.Should().Be(1);
    }

    [Fact]
    public void An_enchant_of_an_empty_slot_is_refused_with_the_slot_name()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();

        fixture.Run(admin, "admin_setew 12").Should().BeFalse();

        notifier.Messages.Should().ContainSingle().Which.Should().Contain("right hand");
    }

    [Fact]
    public void An_enchant_level_outside_the_protocol_range_is_refused()
    {
        using var fixture = AdminFixture.Create();
        var (admin, notifier) = fixture.Player();

        fixture.Run(admin, "admin_setew 70000").Should().BeFalse();

        notifier.Messages.Should().ContainSingle().Which.Should().Contain("between 0 and 65535");
    }
}
