namespace L2.Network.Packets;

/// <summary>A packet's payload is shorter than its parser expects. The connection that sent it is closed.</summary>
public sealed class MalformedPacketException : Exception
{
    public MalformedPacketException(string message)
        : base(message)
    {
    }
}
