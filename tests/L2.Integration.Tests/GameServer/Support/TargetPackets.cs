using FluentAssertions;

namespace L2.Integration.Tests.GameServer.Support;

/// <summary>
/// The client's click and its request to drop the target, and the server's answers to them, read with the layout of the reference's packets.
/// </summary>
internal static class TargetPackets
{
    /// <summary>The opcode of <c>ActionFailed</c>, which answers a click the server refuses or has finished with.</summary>
    public const byte ActionFailedOpcode = 0x1F;

    /// <summary>The opcode of <c>StatusUpdate</c>.</summary>
    public const byte StatusUpdateOpcode = 0x18;

    /// <summary>The opcode of <c>TargetUnselected</c>.</summary>
    public const byte TargetUnselectedOpcode = 0x24;

    /// <summary>The opcode of <c>MyTargetSelected</c>.</summary>
    public const byte MyTargetSelectedOpcode = 0xB9;

    /// <summary>The opcode of <c>ValidateLocation</c>, which the selection of another object sends first.</summary>
    public const byte ValidateLocationOpcode = 0x79;

    private const byte ClientActionOpcode = 0x04;
    private const byte ClientRequestTargetCanceldOpcode = 0x48;
    private const int MaxHpAttribute = 0x0A;
    private const int CurrentHpAttribute = 0x09;

    /// <summary>The client clicks an object: its id, the point of the click, which is zero here, and the kind of click.</summary>
    public static byte[] Click(int objectId, byte actionId) => Build(ClientActionOpcode, writer =>
    {
        writer.Write(objectId);
        writer.Write(0);
        writer.Write(0);
        writer.Write(0);
        writer.Write(actionId);
    });

    /// <summary>The client asks to drop its target. Zero is the plain request.</summary>
    public static byte[] RequestTargetCanceld(short unselect) => Build(ClientRequestTargetCanceldOpcode, writer => writer.Write(unselect));

    /// <summary>Reads a <c>MyTargetSelected</c> packet: the selected object's id and the colour.</summary>
    public static (int ObjectId, int LevelDifference) ReadMyTargetSelected(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(MyTargetSelectedOpcode, "MyTargetSelected");
        var objectId = reader.Int32();
        var levelDifference = reader.Int16();
        reader.Int32();
        reader.ExpectEnd();
        return (objectId, levelDifference);
    }

    /// <summary>Reads a <c>TargetUnselected</c> packet and returns the object's id.</summary>
    public static int ReadTargetUnselected(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(TargetUnselectedOpcode, "TargetUnselected");
        var objectId = reader.Int32();
        reader.Skip(3 * sizeof(int));
        reader.Int32();
        reader.ExpectEnd();
        return objectId;
    }

    /// <summary>Reads a <c>StatusUpdate</c> packet with the maximum and the current HP of a creature.</summary>
    public static (int ObjectId, int MaxHp, int CurrentHp) ReadStatusUpdate(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(StatusUpdateOpcode, "StatusUpdate");
        var objectId = reader.Int32();
        reader.Int32().Should().Be(2, "the maximum and the current HP");
        reader.Int32().Should().Be(MaxHpAttribute);
        var maxHp = reader.Int32();
        reader.Int32().Should().Be(CurrentHpAttribute);
        var currentHp = reader.Int32();
        reader.ExpectEnd();
        return (objectId, maxHp, currentHp);
    }

    private static byte[] Build(byte opcode, Action<BinaryWriter> body)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, System.Text.Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(opcode);
            body(writer);
        }

        return stream.ToArray();
    }
}
