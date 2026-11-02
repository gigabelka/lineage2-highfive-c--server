using FluentAssertions;
using L2.GameServer.Items;
using L2.GameServer.Items.Handlers;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>The calculator item asks the client to open the calculator and is not spent.</summary>
public sealed class CalculatorHandlerTests
{
    private readonly WorldFixture _fixture = WorldFixture.Create();
    private readonly Calculator _handler = new();

    [Fact]
    public void Using_the_calculator_opens_it_with_the_item_id()
    {
        var player = PlayerFixtures.Create(_fixture.Registry, WorldFixture.NextObjectId(), "Counter");
        var notifier = new RecordingNotifier();
        player.Notifier = notifier;
        var item = new ItemInstance(
            WorldFixture.NextObjectId(),
            new ItemTemplate(4393, "Calculator", ItemKind.EtcItem, BodyPart.None, Handler: "Calculator"),
            1,
            0,
            ItemLocation.Inventory,
            0);

        _handler.OnItemUse(player, item, forceUse: false).Should().BeTrue();

        notifier.Calculators.Should().Equal(4393);
    }

    [Fact]
    public void The_handler_is_keyed_by_the_name_the_datapack_gives_the_calculator() =>
        _handler.Keys.Should().Equal("Calculator");
}
