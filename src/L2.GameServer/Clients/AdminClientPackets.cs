#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/{SendBypassBuildCmd,RequestBypassToServer,Say2}.java (the three ways a
// client sends a command: the text after //, a link of an HTML page, and a chat line that may hold a voiced command) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.GameServer.Handlers;
using L2.Network.Packets;

namespace L2.GameServer.Clients;

/// <summary>
/// The text a client typed after <c>//</c>. The reference prefixes it with <c>admin_</c> and dispatches it as a <c>GM</c> command; a character that is not a
/// game master is refused there, without a reply.
/// </summary>
internal sealed class SendBypassBuildCmdPacket : ReadablePacket<GameClient>
{
    private string _command = string.Empty;

    public override bool Read(ref PacketReader reader)
    {
        _command = reader.ReadStringZ();
        return true;
    }

    public override void Run()
    {
        if (_command.Trim().Length > 0)
        {
            Owner.AdminCommand(_command);
        }
    }
}

/// <summary>
/// The command of a link in an HTML page. A link that names an administrative command starts with <c>admin_</c>, which is why the pages write
/// <c>bypass admin_admin</c> and <c>bypass -h admin_spawn_monster</c>: the client drops the <c>-h</c> of the second form.
/// </summary>
internal sealed class BypassToServerPacket : ReadablePacket<GameClient>
{
    private string _command = string.Empty;

    public override bool Read(ref PacketReader reader)
    {
        _command = reader.ReadStringZ();
        return true;
    }

    public override void Run()
    {
        if (_command.Trim().Length > 0)
        {
            Owner.Bypass(_command);
        }
    }
}

/// <summary>
/// A chat line. The port has no chat channels yet, so an ordinary line is not broadcast; a line that starts with a dot is a voiced command, and a line that
/// starts with two slashes is read as an administrator's command, which some client builds send this way instead of the <c>SendBypassBuildCmd</c> packet.
/// </summary>
internal sealed class Say2Packet : ReadablePacket<GameClient>
{
    private string _text = string.Empty;
    private int _type;

    public override bool Read(ref PacketReader reader)
    {
        _text = reader.ReadStringZ();
        if (reader.Remaining < sizeof(int))
        {
            return false;
        }

        _type = reader.ReadInt32();
        if (_type == (int)ChatType.Whisper && reader.Remaining > 0)
        {
            reader.ReadStringZ(); // the character a whisper is for; no chat channel is ported
        }

        return true;
    }

    public override void Run()
    {
        if (_text.Length == 0 || !Enum.IsDefined((ChatType)_type))
        {
            return;
        }

        Owner.Say(_text);
    }
}
