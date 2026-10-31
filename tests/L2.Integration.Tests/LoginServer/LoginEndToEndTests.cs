using FluentAssertions;
using L2.Integration.Tests.LoginServer.Support;
using L2.LoginServer.GameServers;
using Xunit;

namespace L2.Integration.Tests.LoginServer;

/// <summary>
/// The login half and the game half over real loopback sockets: the client's login, the server list, the play request, and the link
/// between the two halves. Nothing here needs the database; the stores are in memory.
/// </summary>
public sealed class LoginEndToEndTests
{
    [Fact]
    public async Task A_client_logs_in_chooses_a_server_that_a_game_server_linked_and_gets_play_permission()
    {
        await using var login = LoginStack.Start();
        var folder = TempFolder();
        await using var game = GameServerStation.Start(login.LinkEndPoint.Port, folder);
        await Wait.UntilAsync(() => login.Registry.CanLogin(1, accessLevel: 0), "the game server to register");

        await using var client = await LoginClientSimulator.ConnectAsync(login.ClientEndPoint);
        var init = await client.ReadInitAsync();

        await client.SendAsync(ClientPackets.GameGuard(init.SessionId));
        (await client.ReceiveAsync())[0].Should().Be(0x0B, "the game guard check is answered with GGAuth");

        await client.SendAsync(ClientPackets.AuthLogin(init.Modulus, "alice", "secret"));
        var loginOk = await client.ReceiveAsync();
        loginOk[0].Should().Be(0x03, "a new account logs in and receives LoginOk");
        var (loginOk1, loginOk2) = ClientPackets.ReadPair(loginOk, 1);

        await client.SendAsync(ClientPackets.ServerList(loginOk1, loginOk2));
        var list = await client.ReceiveAsync();
        list[0].Should().Be(0x04);
        var (count, id, up) = ClientPackets.ReadFirstServer(list);
        count.Should().Be(1);
        id.Should().Be(1);
        up.Should().BeTrue("the game server is authenticated and reported a status");

        await client.SendAsync(ClientPackets.ServerLogin(loginOk1, loginOk2, 1));
        var play = await client.ReceiveAsync();
        play[0].Should().Be(0x07, "the server accepts the client and sends PlayOk");
    }

    [Fact]
    public async Task A_client_is_refused_a_server_that_no_game_server_has_linked()
    {
        await using var login = LoginStack.Start();
        await using var client = await LoginClientSimulator.ConnectAsync(login.ClientEndPoint);
        var init = await client.ReadInitAsync();
        await client.SendAsync(ClientPackets.GameGuard(init.SessionId));
        await client.ReceiveAsync();
        await client.SendAsync(ClientPackets.AuthLogin(init.Modulus, "alice", "secret"));
        var (loginOk1, loginOk2) = ClientPackets.ReadPair(await client.ReceiveAsync(), 1);

        await client.SendAsync(ClientPackets.ServerLogin(loginOk1, loginOk2, 1));

        var refusal = await client.ReceiveAsync();
        refusal[0].Should().Be(0x06, "PlayFail is the answer to a refused play request");
        refusal[1].Should().Be(0x0F, "the reason is ServerOverloaded, as the reference sends");
        (await client.IsClosedAsync()).Should().BeTrue("PlayFail closes the connection");
    }

    [Fact]
    public async Task A_wrong_password_is_reported_with_login_fail_for_an_existing_account()
    {
        await using var login = LoginStack.Start();
        login.Accounts.Add("bob", "right");
        await using var client = await LoginClientSimulator.ConnectAsync(login.ClientEndPoint);
        var init = await client.ReadInitAsync();
        await client.SendAsync(ClientPackets.GameGuard(init.SessionId));
        await client.ReceiveAsync();

        await client.SendAsync(ClientPackets.AuthLogin(init.Modulus, "bob", "wrong"));

        var answer = await client.ReceiveAsync();
        answer[0].Should().Be(0x01, "LoginFail");
        answer[1].Should().Be(0x02, "the reason is UserOrPassWrong");
    }

    [Fact]
    public async Task A_game_server_that_restarts_registers_again_with_the_id_it_was_given()
    {
        await using var login = LoginStack.Start();
        var folder = TempFolder();
        var first = GameServerStation.Start(login.LinkEndPoint.Port, folder);
        await Wait.UntilAsync(() => login.Registry.CanLogin(1, accessLevel: 0), "the first registration");
        await first.StopAsync();
        await Wait.UntilAsync(() => !login.Registry.CanLogin(1, accessLevel: 0), "the login half to drop the first link");

        await using var second = GameServerStation.Start(login.LinkEndPoint.Port, folder);

        await Wait.UntilAsync(() => login.Registry.CanLogin(1, accessLevel: 0), "the second registration");
        login.Games.Inserted.Should().HaveCount(1, "only the first registration creates a row");
        File.ReadAllText(Path.Combine(folder, "hexid.txt")).Should().Contain("ServerID=1", "the assigned id is kept on disk");
        await first.DisposeAsync();
    }

    private static string TempFolder() => Path.Combine(Path.GetTempPath(), "l2-e2e-" + Guid.NewGuid().ToString("N"));
}
