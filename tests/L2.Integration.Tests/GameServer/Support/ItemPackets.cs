using System.Buffers.Binary;
using System.IO;
using System.Text;

namespace L2.Integration.Tests.GameServer.Support;

/// <summary>The client's item and enchant packets, and the decoders of the server's answers, written from the reference's wire format.</summary>
internal static class ItemPackets
{
    /// <summary>The opcode of <c>ChooseInventoryItem</c>.</summary>
    public const byte ChooseInventoryItemOpcode = 0x7C;

    /// <summary>The opcode of <c>EnchantResult</c>.</summary>
    public const byte EnchantResultOpcode = 0x87;

    /// <summary>The client uses an item: its object id and whether the use was forced.</summary>
    public static byte[] UseItem(int objectId, bool ctrl = false) => Build(0x19, writer =>
    {
        writer.Write(objectId);
        writer.Write(ctrl ? 1 : 0);
    });

    /// <summary>The client asks for the enchant of the item it chose.</summary>
    public static byte[] RequestEnchantItem(int objectId) => Build(0x5F, writer => writer.Write(objectId));

    /// <summary>The client chose the item to enchant with its active scroll.</summary>
    public static byte[] TryPutEnchantTarget(int objectId) => Build(0xD0, writer =>
    {
        writer.Write((ushort)0x4C);
        writer.Write(objectId);
    });

    /// <summary>The client chose the support item of the enchant.</summary>
    public static byte[] TryPutEnchantSupport(int supportObjectId, int enchantObjectId) => Build(0xD0, writer =>
    {
        writer.Write((ushort)0x4D);
        writer.Write(supportObjectId);
        writer.Write(enchantObjectId);
    });

    /// <summary>The scroll id of a <c>ChooseInventoryItem</c>.</summary>
    public static int ReadChooseInventoryItem(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(ChooseInventoryItemOpcode, "ChooseInventoryItem");
        var itemId = reader.Int32();
        reader.ExpectEnd();
        return itemId;
    }

    /// <summary>The item's object id, or zero for a refusal, of an <c>ExPutEnchantTargetItemResult</c>.</summary>
    public static int ReadPutEnchantTargetResult(byte[] payload) => ReadExtendedResult(payload, 0x81, "ExPutEnchantTargetItemResult");

    /// <summary>The support item's object id, or zero for a refusal, of an <c>ExPutEnchantSupportItemResult</c>.</summary>
    public static int ReadPutEnchantSupportResult(byte[] payload) => ReadExtendedResult(payload, 0x82, "ExPutEnchantSupportItemResult");

    /// <summary>The result code, the crystal id and the count of an <c>EnchantResult</c>.</summary>
    public static (int Result, int Crystal, long Count) ReadEnchantResult(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(EnchantResultOpcode, "EnchantResult");
        var result = reader.Int32();
        var crystal = reader.Int32();
        var count = reader.Int64();
        reader.ExpectEnd();
        return (result, crystal, count);
    }

    private static int ReadExtendedResult(byte[] payload, ushort id, string name)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(0xFE, name);
        var actual = BinaryPrimitives.ReadUInt16LittleEndian(payload.AsSpan(1));
        if (actual != id)
        {
            throw new InvalidDataException($"The packet was extended id 0x{actual:X4}, not {name} 0x{id:X4}.");
        }

        reader.Skip(sizeof(ushort));
        var result = reader.Int32();
        reader.ExpectEnd();
        return result;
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
