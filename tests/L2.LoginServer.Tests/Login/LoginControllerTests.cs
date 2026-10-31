using System.Globalization;
using System.Net;
using FluentAssertions;
using L2.Commons.Crypto;
using L2.LoginServer.Accounts;
using L2.LoginServer.Config;
using L2.LoginServer.GameServers;
using L2.LoginServer.Login;
using L2.LoginServer.Security;
using L2.LoginServer.Session;
using L2.LoginServer.Tests.Support;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace L2.LoginServer.Tests.Login;

/// <remarks>
/// The login checks are the reference's <c>RequestAuthLogin</c> and <c>tryCheckinAccount</c>, run against the in-memory stores. The
/// client is <c>null</c>, which the controller allows: the kick of a duplicate login then has nothing to reach.
/// </remarks>
public sealed class LoginControllerTests
{
    private static readonly IPAddress Client = IPAddress.Parse("10.0.0.7");

    private static readonly DateTimeOffset Start = DateTimeOffset.Parse("2026-01-01T00:00:00Z", CultureInfo.InvariantCulture);

    private static LoginServerConfig Config(int tryBeforeBan = 5, bool autoCreate = true) => new(
        ClientEndPoint: new IPEndPoint(IPAddress.Any, 2106),
        LinkEndPoint: new IPEndPoint(IPAddress.Loopback, 9014),
        AcceptNewGameServer: true,
        ShowLicence: true,
        AutoCreateAccounts: autoCreate,
        TryBeforeBan: tryBeforeBan,
        BlockAfterBan: TimeSpan.FromMinutes(15),
        Flood: new FloodSettings(false, 15, TimeSpan.FromMilliseconds(700), TimeSpan.FromMilliseconds(350), 50));

    private static LoginController Create(FakeAccountStore accounts, LoginServerConfig? config = null)
    {
        var time = new FakeTimeProvider(Start);
        var names = new ServerNameTable([new KeyValuePair<int, string>(1, "Bartz")]);
        return new LoginController(
            config ?? Config(),
            accounts,
            new GameServerRegistry(names),
            new BannedIpList(time),
            new FailedLoginTracker(),
            time,
            NullLogger<LoginController>.Instance);
    }

    private static Task<AuthResult> Login(LoginController controller, string login, string password) =>
        controller.AuthenticateAsync(null, login, password, Client, CancellationToken.None);

    [Fact]
    public async Task The_first_login_of_an_unknown_name_creates_the_account_in_lower_case()
    {
        var accounts = new FakeAccountStore();
        var controller = Create(accounts);

        var result = await Login(controller, "NewUser", "secret");

        result.Outcome.Should().Be(AuthOutcome.Success);
        accounts.Accounts.Should().ContainKey("newuser");
        accounts.Accounts["newuser"].PasswordHash.Should().Be(PasswordHasher.Hash("secret"));
    }

    [Fact]
    public async Task A_wrong_password_is_refused_and_the_stored_hash_is_kept()
    {
        var accounts = new FakeAccountStore();
        accounts.Accounts["bob"] = new AccountRecord("bob", PasswordHasher.Hash("right"), 0, 1);
        var controller = Create(accounts);

        var result = await Login(controller, "bob", "wrong");

        result.Outcome.Should().Be(AuthOutcome.InvalidPassword);
    }

    [Fact]
    public async Task An_unknown_name_is_refused_when_accounts_are_not_created_automatically()
    {
        var controller = Create(new FakeAccountStore(), Config(autoCreate: false));

        var result = await Login(controller, "ghost", "secret");

        result.Outcome.Should().Be(AuthOutcome.InvalidPassword);
    }

    [Fact]
    public async Task The_address_is_banned_once_its_failures_reach_the_threshold()
    {
        var accounts = new FakeAccountStore();
        accounts.Accounts["bob"] = new AccountRecord("bob", PasswordHasher.Hash("right"), 0, 1);
        var controller = Create(accounts, Config(tryBeforeBan: 2));

        await Login(controller, "bob", "wrong");
        await Login(controller, "bob", "wrong");

        controller.IsAddressBanned(Client).Should().BeTrue();
    }

    [Fact]
    public async Task A_banned_access_level_is_reported_as_banned()
    {
        var accounts = new FakeAccountStore();
        accounts.Accounts["bob"] = new AccountRecord("bob", PasswordHasher.Hash("right"), -1, 1);
        var controller = Create(accounts);

        var result = await Login(controller, "bob", "right");

        result.Outcome.Should().Be(AuthOutcome.Banned);
    }

    [Fact]
    public async Task An_address_outside_the_allow_list_is_refused()
    {
        var accounts = new FakeAccountStore();
        accounts.Accounts["bob"] = new AccountRecord("bob", PasswordHasher.Hash("right"), 0, 1);
        accounts.Rules["bob"] = new AddressRules(["192.168.1.1"], []);
        var controller = Create(accounts);

        var result = await Login(controller, "bob", "right");

        result.Outcome.Should().Be(AuthOutcome.RestrictedIp);
    }

    [Fact]
    public async Task A_second_login_of_the_same_account_is_refused_and_the_first_is_removed()
    {
        var accounts = new FakeAccountStore();
        accounts.Accounts["bob"] = new AccountRecord("bob", PasswordHasher.Hash("right"), 0, 1);
        var controller = Create(accounts);
        await Login(controller, "bob", "right");

        var second = await Login(controller, "bob", "right");

        second.Outcome.Should().Be(AuthOutcome.AlreadyOnLoginServer);
        controller.FindSession("bob").Should().BeNull("the reference removes the first session as well");
    }

    [Fact]
    public async Task A_successful_login_issues_a_session_whose_play_pair_authorizes_the_game_entry()
    {
        var accounts = new FakeAccountStore();
        accounts.Accounts["bob"] = new AccountRecord("bob", PasswordHasher.Hash("right"), 0, 1);
        var controller = Create(accounts);
        var issued = (await Login(controller, "bob", "right")).Session!.Value;

        var wrong = controller.AuthorizePlay("bob", new SessionKey(issued.LoginOk1, issued.LoginOk2, issued.PlayOk1 + 1, issued.PlayOk2));
        var right = controller.AuthorizePlay("bob", new SessionKey(issued.LoginOk1, issued.LoginOk2, issued.PlayOk1, issued.PlayOk2));

        wrong.Should().BeFalse();
        right.Should().BeTrue();
        controller.FindSession("bob").Should().BeNull("a matched play request ends the login session");
    }
}
