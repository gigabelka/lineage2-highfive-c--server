using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace L2.Integration.Tests.GameServer.Support;

/// <summary>The client's package and attribute release packets, and the decoders of the server's answers, written from the reference's wire format.</summary>
internal static class FreightPackets
{
    /// <summary>The client chose the recipient and asks what it may send: the recipient's object id.</summary>
    public static byte[] RequestPackageSendableItemList(int recipientObjectId) => Build(0xA7, writer => writer.Write(recipientObjectId));

    /// <summary>The client sends a package: the recipient's object id and an object id and a count for each item.</summary>
    public static byte[] SendPackage(int recipientObjectId, params (int ObjectId, long Count)[] items) => Build(0xA8, writer =>
    {
        writer.Write(recipientObjectId);
        writer.Write(items.Length);
        foreach (var (objectId, count) in items)
        {
            writer.Write(objectId);
            writer.Write(count);
        }
    });

    /// <summary>The client releases an elemental attribute of an item: its object id and the element.</summary>
    public static byte[] ReleaseAttribute(int objectId, int element) => Build(0xD0, writer =>
    {
        writer.Write((ushort)0x23);
        writer.Write(objectId);
        writer.Write(element);
    });

    /// <summary>One entry of a package window: the object id, the item id and the count.</summary>
    public sealed record PackageEntry(int ObjectId, int ItemId, long Count);

    /// <summary>The recipients of a <c>PackageToList</c>: their object ids and names.</summary>
    public static IReadOnlyList<(int ObjectId, string Name)> ReadPackageToList(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(0xC8, "PackageToList");
        var count = reader.Int32();
        var recipients = new List<(int, string)>(count);
        for (var index = 0; index < count; index++)
        {
            recipients.Add((reader.Int32(), reader.StringZ()));
        }

        reader.ExpectEnd();
        return recipients;
    }

    /// <summary>The recipient, the Adena and the entries of a <c>PackageSendableList</c>.</summary>
    public static (int Recipient, long Adena, IReadOnlyList<PackageEntry> Entries) ReadPackageSendableList(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(0xD2, "PackageSendableList");
        var recipient = reader.Int32();
        var adena = reader.Int64();
        var count = reader.Int32();
        var entries = new List<PackageEntry>(count);
        for (var index = 0; index < count; index++)
        {
            var objectId = reader.Int32();
            var itemId = reader.Int32();
            reader.Int32(); // the place
            var quantity = reader.Int64();
            reader.Int16(); // the second type
            reader.Int16(); // the custom type 1
            reader.Int16(); // whether the item is worn
            reader.Int32(); // the body part
            reader.Int16(); // the enchant level
            reader.Int16(); // the custom type 2
            reader.Int32(); // the augmentation
            reader.Int32(); // the mana
            reader.Int32(); // the time
            reader.Int16(); // the attack element
            reader.Int16(); // the attack element power
            for (var element = 0; element < 6; element++)
            {
                reader.Int16();
            }

            for (var option = 0; option < 3; option++)
            {
                reader.Int16();
            }

            reader.Int32(); // the object id, written a second time
            entries.Add(new PackageEntry(objectId, itemId, quantity));
        }

        reader.ExpectEnd();
        return (recipient, adena, entries);
    }

    /// <summary>One entry of the attribute release window: the item and the price of the release.</summary>
    public sealed record ReleaseEntry(int ObjectId, long Price);

    /// <summary>The entries of an <c>ExShowBaseAttributeCancelWindow</c>.</summary>
    public static IReadOnlyList<ReleaseEntry> ReadAttributeCancelWindow(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(0xFE, "ExShowBaseAttributeCancelWindow");
        var id = BinaryPrimitives.ReadUInt16LittleEndian(payload.AsSpan(1));
        if (id != 0x74)
        {
            throw new InvalidDataException($"The packet was extended id 0x{id:X4}, not ExShowBaseAttributeCancelWindow 0x0074.");
        }

        reader.Skip(sizeof(ushort));
        var count = reader.Int32();
        var entries = new List<ReleaseEntry>(count);
        for (var index = 0; index < count; index++)
        {
            entries.Add(new ReleaseEntry(reader.Int32(), reader.Int64()));
        }

        reader.ExpectEnd();
        return entries;
    }

    /// <summary>The result, the item's object id and the element of an <c>ExBaseAttributeCancelResult</c>.</summary>
    public static (int Result, int ObjectId, int Element) ReadAttributeCancelResult(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(0xFE, "ExBaseAttributeCancelResult");
        var id = BinaryPrimitives.ReadUInt16LittleEndian(payload.AsSpan(1));
        if (id != 0x75)
        {
            throw new InvalidDataException($"The packet was extended id 0x{id:X4}, not ExBaseAttributeCancelResult 0x0075.");
        }

        reader.Skip(sizeof(ushort));
        var result = reader.Int32();
        var objectId = reader.Int32();
        var element = reader.Int32();
        reader.ExpectEnd();
        return (result, objectId, element);
    }

    private static byte[] Build(byte opcode, Action<BinaryWriter> body)
    {
        using var stream = new MemoryStream();
        using (var writer = new BinaryWriter(stream, Encoding.UTF8, leaveOpen: true))
        {
            writer.Write(opcode);
            body(writer);
        }

        return stream.ToArray();
    }
}
