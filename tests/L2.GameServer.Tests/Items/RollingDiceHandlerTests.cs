using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Groups;
using L2.GameServer.Items;
using L2.GameServer.Items.Handlers;
using L2.GameServer.Tests.Support;
using Xunit;

namespace L2.GameServer.Tests.Items;

/// <summary>
/// The dice item rolls a number from one to six, shows the die to the roller and the characters that see it, and tells them the number. The dice flood
/// protector refuses a throw that comes too soon, and the item is never spent.
/// </summary>
public sealed class RollingDiceHandlerTests
{
    private const int DiceItemId = 4232;

    private readonly WorldFixture _fixture = WorldFixture.Create();
    private readonly RollingDice _handler = new();

    [Fact]
    public void A_throw_rolls_one_to_six_and_shows_the_die_in_front_of_the_roller()
    {
        var (player, notifier) = NewPlayer("Gambler", 82512, 148649);

        _handler.OnItemUse(player, Dice(), forceUse: false).Should().BeTrue();

        var roll = notifier.Dice.Should().ContainSingle().Subject;
        roll.ObjectId.Should().Be(player.ObjectId);
        roll.ItemId.Should().Be(DiceItemId);
        roll.Number.Should().BeInRange(1, 6);
        roll.X.Should().Be(player.X + 40, "the die lands forty units in front of the character, whose heading is zero");
        roll.Y.Should().Be(player.Y);
        roll.Z.Should().Be(player.Z);
        notifier.Messages.Should().Equal($"{player.Name} has rolled a {roll.Number}.");
    }

    [Fact]
    public void A_throw_the_dice_protector_refuses_is_told_and_not_rolled()
    {
        var (player, notifier) = NewPlayer("Gambler", 82512, 148649);
        notifier.DiceAllowed = false;

        _handler.OnItemUse(player, Dice(), forceUse: false).Should().BeFalse();

        notifier.Dice.Should().BeEmpty();
        notifier.Messages.Should().Equal(RollingDice.TooSoonMessage);
    }

    [Fact]
    public void A_character_who_sees_the_roller_is_shown_the_die()
    {
        var (player, notifier) = NewPlayer("Gambler", 82512, 148649);
        var (_, witness) = NewPlayer("Onlooker", 82512, 148649);

        _handler.OnItemUse(player, Dice(), forceUse: false).Should().BeTrue();

        var roll = notifier.Dice.Should().ContainSingle().Subject;
        witness.Dice.Should().Equal(roll);
        witness.Messages.Should().BeEmpty("the number is broadcast in a peace zone or to the party, and the roller stands in neither");
    }

    [Fact]
    public void A_party_member_is_told_the_number()
    {
        var (player, notifier) = NewPlayer("Gambler", 82512, 148649);
        var (mate, mateNotifier) = NewPlayer("Partner", 0, 0);
        _ = new Party(player, PartyDistributionType.FindersKeepers, TestParties.Default, _fixture.Scheduler).AddMember(mate);

        _handler.OnItemUse(player, Dice(), forceUse: false).Should().BeTrue();

        var number = notifier.Dice.Should().ContainSingle().Subject.Number;
        mateNotifier.Messages.Should().Equal($"{player.Name} has rolled a {number}.");
        mateNotifier.Dice.Should().BeEmpty("a party member who does not see the roller is told the number, not shown the die");
    }

    [Fact]
    public void The_handler_is_keyed_by_the_name_the_datapack_gives_the_dice() =>
        _handler.Keys.Should().Equal("RollingDice");

    private (Player Player, RecordingNotifier Notifier) NewPlayer(string name, int x, int y)
    {
        var player = PlayerFixtures.Create(_fixture.Registry, WorldFixture.NextObjectId(), name);
        var notifier = new RecordingNotifier();
        player.Notifier = notifier;
        player.SpawnMe(x, y, -3495);
        return (player, notifier);
    }

    private static ItemInstance Dice() =>
        new(
            WorldFixture.NextObjectId(),
            new ItemTemplate(DiceItemId, "Dice", ItemKind.EtcItem, BodyPart.None, Handler: "RollingDice", DefaultAction: ItemActionType.Dice),
            1,
            0,
            ItemLocation.Inventory,
            0);
}
