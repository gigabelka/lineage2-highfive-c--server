#nullable enable
namespace L2.GameServer.Actors;

/// <summary>
/// The client of a character: what a game command tells it. A character that a client drives has one; a bridge agent, and a character in a unit test,
/// has none, and every notification is then dropped.
/// </summary>
public interface IPlayerNotifier
{
    /// <summary>Shows an HTML page in the character's window.</summary>
    void SendHtml(string html);

    /// <summary>Shows a short line of text, as the reference's <c>sendSysMessage</c> does.</summary>
    void SendMessage(string message);

    /// <summary>Sends the character's item list again, as the reference's <c>sendItemList</c> does.</summary>
    void SendItems();

    /// <summary>Sends the character's own info again, after a change the client has to show.</summary>
    void SendUserInfo();

    /// <summary>Moves the character on the client to the point the server has for it.</summary>
    void SendTeleport(int x, int y, int z, int heading);

    /// <summary>Tells the client that the character was revived.</summary>
    void SendRevive();

    /// <summary>Tells the client that the character died.</summary>
    void SendDie(bool canTeleport);

    /// <summary>
    /// Closes the connection of the character, as the reference's <c>Disconnection.storeAndDeleteWith</c> does. The character leaves the world and is saved
    /// by the disconnect. A character that no client drives has nothing to close, so an administrative kick of one does nothing.
    /// </summary>
    void Disconnect();
}
