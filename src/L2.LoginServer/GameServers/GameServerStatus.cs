namespace L2.LoginServer.GameServers;

/// <summary>The status a game server reports. The values are the reference's <c>ServerStatus</c> constants.</summary>
public enum GameServerStatus
{
    Auto = 0,
    Good = 1,
    Normal = 2,
    Full = 3,
    Down = 4,
    GmOnly = 5,
}
