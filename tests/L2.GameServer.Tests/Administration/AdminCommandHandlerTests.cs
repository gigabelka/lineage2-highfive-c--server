using FluentAssertions;
using L2.GameServer.Actors;
using L2.GameServer.Administration;
using L2.GameServer.Handlers;
using L2.GameServer.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace L2.GameServer.Tests.Administration;

/// <summary>
/// The dispatcher: a character that is not a game master is ignored, a game master is checked against the command's right, an unknown command and a failing
/// handler answer through the character's notifier, and the handler receives the command line as the client sent it.
/// </summary>
public sealed class AdminCommandHandlerTests
{
    [Fact]
    public void A_character_that_is_not_a_game_master_is_ignored_without_a_message()
    {
        var (dispatcher, handler, notifier) = Setup();
        var player = Player(accessLevel: 0, notifier);

        dispatcher.OnCommand(player, "admin_fake").Should().BeFalse();

        handler.Calls.Should().BeEmpty();
        notifier.Messages.Should().BeEmpty();
    }

    [Fact]
    public void A_game_master_runs_the_command_of_its_level_and_the_handler_gets_the_whole_line()
    {
        var (dispatcher, handler, notifier) = Setup();
        var player = Player(accessLevel: 30, notifier);

        dispatcher.OnCommand(player, "admin_fake one two").Should().BeTrue();

        handler.Calls.Should().Equal("admin_fake one two");
    }

    [Fact]
    public void A_game_master_is_refused_a_command_of_a_higher_level_and_is_told_why()
    {
        var (dispatcher, handler, notifier) = Setup();
        var player = Player(accessLevel: 30, notifier);

        dispatcher.OnCommand(player, "admin_high").Should().BeFalse();

        handler.Calls.Should().BeEmpty();
        notifier.Messages.Should().ContainSingle().Which.Should().Contain("access rights");
    }

    [Fact]
    public void A_higher_level_reaches_a_lower_command_through_its_child_chain()
    {
        var (dispatcher, handler, notifier) = Setup();
        var player = Player(accessLevel: 100, notifier);

        dispatcher.OnCommand(player, "admin_fake").Should().BeTrue();

        handler.Calls.Should().Equal("admin_fake");
    }

    [Fact]
    public void An_unknown_command_answers_that_it_does_not_exist()
    {
        var (dispatcher, handler, notifier) = Setup();
        var player = Player(accessLevel: 100, notifier);

        dispatcher.OnCommand(player, "admin_missing").Should().BeFalse();

        handler.Calls.Should().BeEmpty();
        notifier.Messages.Should().ContainSingle().Which.Should().Contain("does not exist");
    }

    [Fact]
    public void The_command_is_found_without_regard_to_case()
    {
        var (dispatcher, handler, notifier) = Setup();
        var player = Player(accessLevel: 30, notifier);

        dispatcher.OnCommand(player, "ADMIN_FAKE").Should().BeTrue();

        handler.Calls.Should().ContainSingle();
    }

    [Fact]
    public void A_handler_that_throws_is_reported_and_does_not_escape_the_dispatcher()
    {
        var (dispatcher, handler, notifier) = Setup();
        var player = Player(accessLevel: 30, notifier);

        dispatcher.OnCommand(player, "admin_throw").Should().BeFalse();

        handler.Calls.Should().ContainSingle();
        notifier.Messages.Should().ContainSingle().Which.Should().Contain("boom");
    }

    [Fact]
    public void A_command_that_asks_for_a_confirmation_runs_at_once_because_the_dialog_is_not_ported()
    {
        var (dispatcher, handler, notifier) = Setup();
        var player = Player(accessLevel: 30, notifier);

        dispatcher.OnCommand(player, "admin_confirm", useConfirm: true).Should().BeTrue();

        handler.Calls.Should().Equal("admin_confirm");
    }

    private static (AdminCommandHandler Dispatcher, RecordingHandler Handler, RecordingNotifier Notifier) Setup()
    {
        var data = new AdminData(
        [
            Level(0),
            Level(30, isGm: true),
            Level(70, child: 30, isGm: true),
            Level(100, child: 70, isGm: true),
        ],
        [
            new AdminCommandRight("admin_fake", "A fake command.", 30, false),
            new AdminCommandRight("admin_high", "A high command.", 100, false),
            new AdminCommandRight("admin_throw", "A failing command.", 30, false),
            new AdminCommandRight("admin_confirm", "A confirmed command.", 30, true),
        ]);

        var handler = new RecordingHandler();
        var registries = HandlerRegistries.CreateEmpty();
        registries.Admin.Register(handler);
        var dispatcher = new AdminCommandHandler(data, registries, NullLogger<AdminCommandHandler>.Instance);
        return (dispatcher, handler, new RecordingNotifier());
    }

    private static Player Player(int accessLevel, RecordingNotifier notifier)
    {
        var fixture = WorldFixture.Create();
        var player = PlayerFixtures.Create(fixture.Registry, WorldFixture.NextObjectId(), "Admin", accessLevel: accessLevel);
        player.Notifier = notifier;
        return player;
    }

    private static AccessLevel Level(int level, int child = 0, bool isGm = false) => new(
        level,
        "Level",
        NameColor: 0xFFFFFF,
        TitleColor: 0xFFFFFF,
        child,
        isGm,
        AllowPeaceAttack: false,
        AllowFixedRes: false,
        AllowTransaction: true,
        AllowAltG: false,
        GiveDamage: true,
        TakeAggro: true,
        GainExp: true);

    private sealed class RecordingHandler : IAdminCommandHandler
    {
        public List<string> Calls { get; } = [];

        public IReadOnlyList<string> Keys { get; } = ["admin_fake", "admin_high", "admin_throw", "admin_confirm"];

        public bool OnCommand(string command, Player player)
        {
            Calls.Add(command);
            if (command.StartsWith("admin_throw", StringComparison.OrdinalIgnoreCase))
            {
                throw new InvalidOperationException("boom");
            }

            return true;
        }
    }
}
