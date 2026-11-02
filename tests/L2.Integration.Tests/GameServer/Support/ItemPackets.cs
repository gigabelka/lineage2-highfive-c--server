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

    /// <summary>The opcode of <c>ShowCalculator</c>.</summary>
    public const byte ShowCalculatorOpcode = 0xE2;

    /// <summary>The opcode of <c>Dice</c>.</summary>
    public const byte DiceOpcode = 0xDA;

    /// <summary>The opcode of the extended packets.</summary>
    public const byte ExtendedOpcode = 0xFE;

    /// <summary>The second id of <c>ExUseSharedGroupItem</c>.</summary>
    public const ushort UseSharedGroupItemId = 0x4A;

    /// <summary>The time an item of a shared reuse group stays disabled: the item, the group, the time left and the delay, in seconds.</summary>
    public sealed record SharedGroupReuse(int ItemId, int Group, int RemainingSeconds, int TotalSeconds);

    public static SharedGroupReuse ReadUseSharedGroupItem(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(ExtendedOpcode, "Extended");
        var id = reader.Int16();
        if (id != UseSharedGroupItemId)
        {
            throw new InvalidDataException($"The extended packet was 0x{id:X2}, not ExUseSharedGroupItem 0x{UseSharedGroupItemId:X2}.");
        }

        var reuse = new SharedGroupReuse(reader.Int32(), reader.Int32(), reader.Int32(), reader.Int32());
        reader.ExpectEnd();
        return reuse;
    }

    /// <summary>The calculator item the client was asked to open.</summary>
    public static int ReadShowCalculator(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(ShowCalculatorOpcode, "ShowCalculator");
        var calculatorId = reader.Int32();
        reader.ExpectEnd();
        return calculatorId;
    }

    /// <summary>A dice roll: the roller's object id, the dice item, the number and the point the die lands at.</summary>
    public sealed record DiceRoll(int ObjectId, int ItemId, int Number, int X, int Y, int Z);

    public static DiceRoll ReadDice(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(DiceOpcode, "Dice");
        var roll = new DiceRoll(reader.Int32(), reader.Int32(), reader.Int32(), reader.Int32(), reader.Int32(), reader.Int32());
        reader.ExpectEnd();
        return roll;
    }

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

    /// <summary>The client asks for the attribute enchant of an item, or cancels with -1.</summary>
    public static byte[] RequestEnchantItemAttribute(int objectId) => Build(0xD0, writer =>
    {
        writer.Write((ushort)0x35);
        writer.Write(objectId);
    });

    /// <summary>The client cancels the enchant it started with a scroll.</summary>
    public static byte[] CancelEnchantItem() => Build(0xD0, writer => writer.Write((ushort)0x4E));

    /// <summary>The client asks to draw a henna: its dye id.</summary>
    public static byte[] RequestHennaEquip(int dyeId) => Build(0x6F, writer => writer.Write(dyeId));

    /// <summary>The client asks to remove a worn henna: its dye id.</summary>
    public static byte[] RequestHennaRemove(int dyeId) => Build(0x72, writer => writer.Write(dyeId));

    /// <summary>The client opened the henna window. The value it carries is unused.</summary>
    public static byte[] RequestHennaItemList() => Build(0xC3, writer => writer.Write(0));

    /// <summary>One change of an <c>InventoryUpdate</c>: its kind, the item and the count after the change.</summary>
    public sealed record InventoryChange(short Kind, int ObjectId, int ItemId, long Count, short Enchant);

    /// <summary>The changes of an <c>InventoryUpdate</c>.</summary>
    public static IReadOnlyList<InventoryChange> ReadInventoryUpdate(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(0x21, "InventoryUpdate");
        var count = reader.Int16();
        var changes = new List<InventoryChange>(count);
        for (var index = 0; index < count; index++)
        {
            var kind = reader.Int16();
            var objectId = reader.Int32();
            var itemId = reader.Int32();
            reader.Int32(); // the place
            var quantity = reader.Int64();
            reader.Int16(); // the second type
            reader.Int16(); // the custom type 1
            reader.Int16(); // whether the item is worn
            reader.Int32(); // the body part
            var enchant = reader.Int16();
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

            changes.Add(new InventoryChange(kind, objectId, itemId, quantity, enchant));
        }

        reader.ExpectEnd();
        return changes;
    }

    /// <summary>One henna of the <c>HennaEquipList</c>: its dye, the dye item, the count and the fee it costs, and whether the class may wear it.</summary>
    public sealed record HennaEquipEntry(int DyeId, int DyeItemId, long WearCount, long WearFee, int Allowed);

    /// <summary>The Adena, the slots and the hennas of a <c>HennaEquipList</c>.</summary>
    public static (long Adena, int Slots, IReadOnlyList<HennaEquipEntry> Entries) ReadHennaEquipList(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(0xEE, "HennaEquipList");
        var adena = reader.Int64();
        var slots = reader.Int32();
        var count = reader.Int32();
        var entries = new List<HennaEquipEntry>(count);
        for (var index = 0; index < count; index++)
        {
            entries.Add(new HennaEquipEntry(reader.Int32(), reader.Int32(), reader.Int64(), reader.Int64(), reader.Int32()));
        }

        reader.ExpectEnd();
        return (adena, slots, entries);
    }

    /// <summary>The opcode of <c>WareHouseDepositList</c>.</summary>
    public const byte WarehouseDepositListOpcode = 0x41;

    /// <summary>The opcode of <c>WareHouseWithdrawalList</c>.</summary>
    public const byte WarehouseWithdrawalListOpcode = 0x42;

    /// <summary>The client deposits items into the warehouse it has open: an object id and a count for each.</summary>
    public static byte[] DepositToWarehouse(params (int ObjectId, long Count)[] items) => Build(0x3B, writer => WriteTransfers(writer, items));

    /// <summary>The client withdraws items from the warehouse it has open: an object id and a count for each.</summary>
    public static byte[] WithdrawFromWarehouse(params (int ObjectId, long Count)[] items) => Build(0x3C, writer => WriteTransfers(writer, items));

    private static void WriteTransfers(BinaryWriter writer, (int ObjectId, long Count)[] items)
    {
        writer.Write(items.Length);
        foreach (var (objectId, count) in items)
        {
            writer.Write(objectId);
            writer.Write(count);
        }
    }

    /// <summary>One entry of a warehouse window: the object id, the item id, the place, the count and the enchant level.</summary>
    public sealed record WarehouseEntry(int ObjectId, int ItemId, int Location, long Count, short Enchant);

    /// <summary>The kind, the Adena and the entries of a deposit or a withdrawal window.</summary>
    public static (short Type, long Adena, IReadOnlyList<WarehouseEntry> Entries) ReadWarehouseList(byte[] payload, bool deposit)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(deposit ? WarehouseDepositListOpcode : WarehouseWithdrawalListOpcode, deposit ? "WareHouseDepositList" : "WareHouseWithdrawalList");
        var type = reader.Int16();
        var adena = reader.Int64();
        var count = reader.Int16();
        var entries = new List<WarehouseEntry>(count);
        for (var index = 0; index < count; index++)
        {
            var objectId = reader.Int32();
            var itemId = reader.Int32();
            var location = reader.Int32();
            var quantity = reader.Int64();
            reader.Int16(); // the second type
            reader.Int16(); // the custom type 1
            reader.Int16(); // whether the item is worn
            reader.Int32(); // the body part
            var enchant = reader.Int16();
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
            entries.Add(new WarehouseEntry(objectId, itemId, location, quantity, enchant));
        }

        reader.ExpectEnd();
        return (type, adena, entries);
    }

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

    /// <summary>The stone's item id, the six element flags and the highest level, of an <c>ExChooseInventoryAttributeItem</c>.</summary>
    public static (int ItemId, IReadOnlyList<int> Elements, int MaxLevel) ReadChooseInventoryAttributeItem(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(0xFE, "ExChooseInventoryAttributeItem");
        var id = BinaryPrimitives.ReadUInt16LittleEndian(payload.AsSpan(1));
        if (id != 0x62)
        {
            throw new InvalidDataException($"The packet was extended id 0x{id:X4}, not ExChooseInventoryAttributeItem 0x0062.");
        }

        reader.Skip(sizeof(ushort));
        var itemId = reader.Int32();
        var elements = new List<int>(6);
        for (var element = 0; element < 6; element++)
        {
            elements.Add(reader.Int32());
        }

        var maxLevel = reader.Int32();
        reader.ExpectEnd();
        return (itemId, elements, maxLevel);
    }

    /// <summary>The power an attribute enchant attempt added, of an <c>ExAttributeEnchantResult</c>.</summary>
    public static int ReadAttributeEnchantResult(byte[] payload) => ReadExtendedResult(payload, 0x61, "ExAttributeEnchantResult");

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
