using L2.GameServer.Actors;

namespace L2.GameServer.Tests.Support;

/// <summary>A character's client, replaced by a list of everything it would have been told.</summary>
internal sealed class RecordingNotifier : IPlayerNotifier
{
    public List<string> Messages { get; } = [];

    public List<string> Pages { get; } = [];

    public int ItemsSent { get; private set; }

    public int UserInfosSent { get; private set; }

    public List<(int X, int Y, int Z, int Heading)> Teleports { get; } = [];

    public int RevivesSent { get; private set; }

    public List<bool> DeathsSent { get; } = [];

    /// <summary>How many times the character was told to disconnect, as an administrative kick does.</summary>
    public int Disconnects { get; private set; }

    public void SendHtml(string html) => Pages.Add(html);

    public void SendMessage(string message) => Messages.Add(message);

    public void SendItems() => ItemsSent++;

    public void SendUserInfo() => UserInfosSent++;

    public void SendTeleport(int x, int y, int z, int heading) => Teleports.Add((x, y, z, heading));

    public void SendRevive() => RevivesSent++;

    public void SendDie(bool canTeleport) => DeathsSent.Add(canTeleport);

    public void Disconnect() => Disconnects++;
}
