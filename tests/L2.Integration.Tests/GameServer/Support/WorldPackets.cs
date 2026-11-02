namespace L2.Integration.Tests.GameServer.Support;

/// <summary>
/// The enter-world packets: the client's <c>EnterWorld</c>, and the decoders of the server's <c>UserInfo</c> and <c>ItemList</c>. The decoders read the
/// fields in the order of the reference's <c>writeImpl</c>, and each one ends with <see cref="PayloadReader.ExpectEnd"/>, so a field the port writes that
/// the decoder does not know fails the test.
/// </summary>
internal static class WorldPackets
{
    /// <summary>The opcode of <c>Die</c>, from the reference's <c>ServerPackets</c> table.</summary>
    public const byte DieOpcode = 0x00;

    /// <summary>The opcode of <c>Revive</c>, from the reference's <c>ServerPackets</c> table.</summary>
    public const byte ReviveOpcode = 0x01;

    /// <summary>The opcode of <c>TeleportToLocation</c>, from the reference's <c>ServerPackets</c> table.</summary>
    public const byte TeleportToLocationOpcode = 0x22;

    /// <summary>The opcode of <c>ValidateLocation</c>, from the reference's <c>ServerPackets</c> table.</summary>
    public const byte ValidateLocationOpcode = 0x79;

    /// <summary>The opcode of <c>UserInfo</c>, from the reference's <c>ServerPackets</c> table.</summary>
    public const byte UserInfoOpcode = 0x32;

    /// <summary>The opcode of <c>ItemList</c>, from the reference's <c>ServerPackets</c> table.</summary>
    public const byte ItemListOpcode = 0x11;

    /// <summary>The opcode of <c>HennaInfo</c>, from the reference's <c>ServerPackets</c> table.</summary>
    public const byte HennaInfoOpcode = 0xE5;

    /// <summary>The opcode of <c>SkillList</c>, from the reference's <c>ServerPackets</c> table.</summary>
    public const byte SkillListOpcode = 0x5F;

    /// <summary>One entry of a <c>SkillList</c>: the passive flag, the level, the id, the disabled byte and the enchant byte.</summary>
    public sealed record SkillEntry(int Id, int Level, bool Passive, bool Disabled, bool Enchantable);

    /// <summary>Reads a <c>SkillList</c>.</summary>
    public static IReadOnlyList<SkillEntry> ReadSkillList(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(SkillListOpcode, "SkillList");
        var count = reader.Int32();
        var skills = new List<SkillEntry>(count);
        for (var i = 0; i < count; i++)
        {
            var passive = reader.Int32() != 0;
            var level = reader.Int32();
            var id = reader.Int32();
            var disabled = reader.Byte() != 0;
            var enchantable = reader.Byte() != 0;
            skills.Add(new SkillEntry(id, level, passive, disabled, enchantable));
        }

        reader.ExpectEnd();
        return skills;
    }

    /// <summary>The fields of a <c>HennaInfo</c>: the six bonuses, the slot count and the worn dye ids.</summary>
    public sealed record HennaInfo(
        int Intelligence,
        int Strength,
        int Constitution,
        int Mentality,
        int Dexterity,
        int Wittiness,
        int Slots,
        IReadOnlyList<int> DyeIds);

    /// <summary>Reads a <c>HennaInfo</c>.</summary>
    public static HennaInfo ReadHennaInfo(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(HennaInfoOpcode, "HennaInfo");
        var intelligence = reader.Byte();
        var strength = reader.Byte();
        var constitution = reader.Byte();
        var mentality = reader.Byte();
        var dexterity = reader.Byte();
        var wittiness = reader.Byte();
        var slots = reader.Int32();
        var count = reader.Int32();
        var dyes = new List<int>(count);
        for (var i = 0; i < count; i++)
        {
            dyes.Add(reader.Int32());
            reader.Int32(); // the value the reference always writes as one
        }

        reader.ExpectEnd();
        return new HennaInfo(intelligence, strength, constitution, mentality, dexterity, wittiness, slots, dyes);
    }

    /// <summary>The client's enter-world packet. The reference's packet carries 104 bytes of values the server does not read; the test sends zeros.</summary>
    public static byte[] EnterWorld()
    {
        var payload = new byte[1 + 104];
        payload[0] = 0x11;
        return payload;
    }

    /// <summary>The fields of a <c>UserInfo</c> the tests check. The attack and defence values are the zeros the port writes until M5.</summary>
    public sealed record UserInfo(
        int X,
        int Y,
        int Z,
        int ObjectId,
        string Name,
        int Race,
        int Sex,
        int BaseClass,
        int Level,
        long Exp,
        double Progress,
        int Strength,
        int Dexterity,
        int Constitution,
        int Intelligence,
        int Wittiness,
        int Mentality,
        int MaxHp,
        int CurrentHp,
        int MaxMp,
        int CurrentMp,
        int Sp,
        int WeaponFlag,
        IReadOnlyList<int> PaperdollObjectIds,
        IReadOnlyList<int> PaperdollItemIds,
        int RunSpeed,
        int WalkSpeed,
        double CollisionRadius,
        double CollisionHeight,
        int HairStyle,
        int HairColor,
        int Face,
        string Title,
        int InventoryLimit,
        int ClassId,
        int MaxCp,
        int CurrentCp,
        int NameColor,
        int TitleColor,
        int Running,
        int AttackElement,
        int Vitality);

    /// <summary>One item of an <c>ItemList</c>, with the fields the item info writes.</summary>
    public sealed record ItemEntry(int ObjectId, int ItemId, int Location, long Count, int Type2, bool Equipped, int BodyPart, int Enchant, int Mana, int Time);

    /// <summary>Reads a <c>UserInfo</c> packet, field by field.</summary>
    public static UserInfo ReadUserInfo(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(UserInfoOpcode, "UserInfo");
        var x = reader.Int32();
        var y = reader.Int32();
        var z = reader.Int32();
        reader.Int32(); // the vehicle
        var objectId = reader.Int32();
        var name = reader.StringZ();
        var race = reader.Int32();
        var sex = reader.Int32();
        var baseClass = reader.Int32();
        var level = reader.Int32();
        var exp = reader.Int64();
        var progress = reader.Double();
        var strength = reader.Int32();
        var dexterity = reader.Int32();
        var constitution = reader.Int32();
        var intelligence = reader.Int32();
        var wittiness = reader.Int32();
        var mentality = reader.Int32();
        var maxHp = reader.Int32();
        var currentHp = reader.Int32();
        var maxMp = reader.Int32();
        var currentMp = reader.Int32();
        var sp = reader.Int32();
        reader.Int32(); // the current load
        reader.Int32(); // the maximum load
        var weaponFlag = reader.Int32();
        var objectIds = ReadPaperdoll(reader);
        var itemIds = ReadPaperdoll(reader);
        ReadPaperdoll(reader); // the augmentations
        reader.Int32(); // the talisman slots
        reader.Int32(); // whether a cloak can be worn
        for (var attribute = 0; attribute < 11; attribute++)
        {
            reader.Int32(); // P. Atk. to the PvP flag: zero until M5
        }

        reader.Int32(); // karma
        var runSpeed = reader.Int32();
        var walkSpeed = reader.Int32();
        reader.Int32(); // the swimming run speed
        reader.Int32(); // the swimming walk speed
        for (var flying = 0; flying < 4; flying++)
        {
            reader.Int32(); // the flying speeds
        }

        reader.Double(); // the movement multiplier
        reader.Double(); // the attack speed multiplier
        var radius = reader.Double();
        var height = reader.Double();
        var hairStyle = reader.Int32();
        var hairColor = reader.Int32();
        var face = reader.Int32();
        reader.Int32(); // the builder level
        var title = reader.StringZ();
        for (var clan = 0; clan < 5; clan++)
        {
            reader.Int32(); // the clan, its crests, the ally and the siege relation
        }

        reader.Byte(); // the mount type
        reader.Byte(); // the private store type
        reader.Byte(); // the dwarven craft
        reader.Int32(); // PK kills
        reader.Int32(); // PvP kills
        reader.Int16(); // the cubics
        reader.Byte(); // the party room
        reader.Int32(); // the abnormal visual effects
        reader.Byte(); // water or flying
        reader.Int32(); // the clan privileges
        reader.Int16(); // recommendations left
        reader.Int16(); // recommendations received
        reader.Int32(); // the mount's NPC id
        var inventoryLimit = reader.Int16();
        var classId = reader.Int32();
        reader.Int32(); // the special effects
        var maxCp = reader.Int32();
        var currentCp = reader.Int32();
        reader.Byte(); // the enchant effect
        reader.Byte(); // the team
        reader.Int32(); // the large clan crest
        reader.Byte(); // noble
        reader.Byte(); // hero
        reader.Byte(); // fishing
        reader.Int32(); // the fishing point, x
        reader.Int32(); // y
        reader.Int32(); // z
        var nameColor = reader.Int32();
        var running = reader.Byte();
        reader.Int32(); // the pledge class
        reader.Int32(); // the pledge type
        var titleColor = reader.Int32();
        reader.Int32(); // the cursed weapon level
        reader.Int32(); // the transformation
        var attackElement = reader.Int16();
        reader.Int16(); // the attack element power
        for (var element = 0; element < 6; element++)
        {
            reader.Int16(); // the defence against each element
        }

        reader.Int32(); // the agathion
        reader.Int32(); // the fame
        reader.Int32(); // the minimap
        var vitality = reader.Int32();
        reader.Int32(); // the special abnormal visual effect
        reader.ExpectEnd();

        return new UserInfo(
            x,
            y,
            z,
            objectId,
            name,
            race,
            sex,
            baseClass,
            level,
            exp,
            progress,
            strength,
            dexterity,
            constitution,
            intelligence,
            wittiness,
            mentality,
            maxHp,
            currentHp,
            maxMp,
            currentMp,
            sp,
            weaponFlag,
            objectIds,
            itemIds,
            runSpeed,
            walkSpeed,
            radius,
            height,
            hairStyle,
            hairColor,
            face,
            title,
            inventoryLimit,
            classId,
            maxCp,
            currentCp,
            nameColor,
            titleColor,
            running,
            attackElement,
            vitality);
    }

    /// <summary>Reads an <c>ItemList</c> packet and returns its items. The list has no inventory block.</summary>
    public static IReadOnlyList<ItemEntry> ReadItemList(byte[] payload, out bool showWindow)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(ItemListOpcode, "ItemList");
        showWindow = reader.Int16() != 0;
        var count = reader.Int16();
        var items = new List<ItemEntry>();
        for (var index = 0; index < count; index++)
        {
            var objectId = reader.Int32();
            var itemId = reader.Int32();
            var location = reader.Int32();
            var quantity = reader.Int64();
            var type2 = reader.Int16();
            reader.Int16(); // the custom type 1
            var equipped = reader.Int16() != 0;
            var bodyPart = reader.Int32();
            var enchant = reader.Int16();
            reader.Int16(); // the custom type 2
            reader.Int32(); // the augmentation
            var mana = reader.Int32();
            var time = reader.Int32();
            reader.Int16(); // the attack element
            reader.Int16(); // the attack element power
            for (var element = 0; element < 6; element++)
            {
                reader.Int16(); // the defence against each element
            }

            for (var option = 0; option < 3; option++)
            {
                reader.Int16(); // the enchant options
            }

            items.Add(new ItemEntry(objectId, itemId, location, quantity, type2, equipped, bodyPart, enchant, mana, time));
        }

        reader.Int16(); // the inventory block: none
        reader.ExpectEnd();
        return items;
    }

    /// <summary>
    /// The client's walk to a point: the target, the origin it started from, and the movement mode, which is one for the mouse and zero for the cursor keys.
    /// </summary>
    public static byte[] MoveToLocation(int targetX, int targetY, int targetZ, int originX, int originY, int originZ, int mode) => Build(0x0F, writer =>
    {
        writer.Write(targetX);
        writer.Write(targetY);
        writer.Write(targetZ);
        writer.Write(originX);
        writer.Write(originY);
        writer.Write(originZ);
        writer.Write(mode);
    });

    /// <summary>The client's report of its place: the point, the heading and the vehicle, which is none.</summary>
    public static byte[] ValidatePosition(int x, int y, int z, int heading) => Build(0x59, writer =>
    {
        writer.Write(x);
        writer.Write(y);
        writer.Write(z);
        writer.Write(heading);
        writer.Write(0);
    });

    /// <summary>Reads a <c>ValidateLocation</c> packet: the object id, the point and the heading the server has.</summary>
    public static (int ObjectId, int X, int Y, int Z, int Heading) ReadValidateLocation(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(ValidateLocationOpcode, "ValidateLocation");
        var objectId = reader.Int32();
        var x = reader.Int32();
        var y = reader.Int32();
        var z = reader.Int32();
        var heading = reader.Int32();
        reader.ExpectEnd();
        return (objectId, x, y, z, heading);
    }

    /// <summary>The client's request to return to a point after its death. The point is the type the reference reads.</summary>
    public static byte[] RequestRestartPoint(int pointType) => Build(0x7D, writer => writer.Write(pointType));

    /// <summary>Reads a <c>Die</c> packet: the object id and whether the character may teleport. The six flags after them are zero in the sandbox.</summary>
    public static (int ObjectId, bool CanTeleport) ReadDie(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(DieOpcode, "Die");
        var objectId = reader.Int32();
        var canTeleport = reader.Int32() != 0;
        for (var flag = 0; flag < 6; flag++)
        {
            reader.Int32(); // the clan hall, castle, headquarters, sweep, fixed and fortress flags
        }

        reader.ExpectEnd();
        return (objectId, canTeleport);
    }

    /// <summary>Reads a <c>Revive</c> packet and returns the object id.</summary>
    public static int ReadRevive(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(ReviveOpcode, "Revive");
        var objectId = reader.Int32();
        reader.ExpectEnd();
        return objectId;
    }

    /// <summary>Reads a <c>TeleportToLocation</c> packet: the object id, the point and the heading. The fade flag is read and not returned.</summary>
    public static (int ObjectId, int X, int Y, int Z, int Heading) ReadTeleportToLocation(byte[] payload)
    {
        var reader = new PayloadReader(payload);
        reader.ExpectOpcode(TeleportToLocationOpcode, "TeleportToLocation");
        var objectId = reader.Int32();
        var x = reader.Int32();
        var y = reader.Int32();
        var z = reader.Int32();
        reader.Int32(); // the fade or instant flag
        var heading = reader.Int32();
        reader.ExpectEnd();
        return (objectId, x, y, z, heading);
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

    /// <summary>The 26 values of one paperdoll array, in the reference's order.</summary>
    private static int[] ReadPaperdoll(PayloadReader reader)
    {
        var values = new int[26];
        for (var entry = 0; entry < values.Length; entry++)
        {
            values[entry] = reader.Int32();
        }

        return values;
    }
}
