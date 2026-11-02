#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/serverpackets/CharSelectionInfo.java (loadCharacterSelectInfo and restoreChar) and network/GameClient.java (deleteCharByObjId and markToDeleteChar) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using Dapper;
using L2.Commons.Database;
using L2.GameServer.Data;
using L2.GameServer.Items;

namespace L2.GameServer.Characters;

/// <summary>
/// The <c>characters</c> and <c>items</c> tables, with the statements the reference runs for the selection and the deletion. The other
/// <c>character_*</c> rows of a character are removed with it by the milestones that fill those tables.
/// </summary>
public sealed class MySqlCharacterStore(IDbConnectionFactory connections) : ICharacterStore
{
    // loadCharacterSelectInfo, with the columns restoreChar reads. The reference's getInt returns 0 for NULL, so nullable columns are read as nullable
    // and defaulted in ToRecord.
    private const string ListSql = """
        SELECT charId AS ObjectId, char_name AS Name, account_name AS AccountName, race AS RaceId, classid AS ClassId,
               base_class AS BaseClassId, sex AS Sex, face AS Face, hairStyle AS HairStyle, hairColor AS HairColor, level AS Level,
               exp AS Exp, sp AS Sp, vitality_points AS VitalityPoints, maxHp AS MaxHp, curHp AS CurrentHp, maxMp AS MaxMp,
               curMp AS CurrentMp, maxCp AS MaxCp, curCp AS CurrentCp, karma AS Karma, pkkills AS PkKills, pvpkills AS PvpKills, clanid AS ClanId, x AS X, y AS Y, z AS Z,
               accesslevel AS AccessLevel, deletetime AS DeleteTime, lastAccess AS LastAccess, title AS Title, nobless AS IsNoble
        FROM characters
        WHERE account_name = @AccountName
        ORDER BY createDate
        """;

    // The worn items of several characters at once: the paperdoll rows of the item table, with the slot in loc_data.
    private const string PaperdollSql = """
        SELECT owner_id AS OwnerId, loc_data AS Slot, item_id AS ItemId, enchant_level AS EnchantLevel
        FROM items
        WHERE loc = 'PAPERDOLL' AND owner_id IN @OwnerIds
        """;

    // markToDeleteChar, with the delay of DeleteCharAfterDays.
    private const string SetDeleteTimeSql = "UPDATE characters SET deletetime = @DeleteTime WHERE charId = @ObjectId";

    // deleteCharByObjId: the items the character owns, then the character.
    private const string DeleteItemsSql = "DELETE FROM items WHERE owner_id = @ObjectId";
    private const string DeleteCharacterSql = "DELETE FROM characters WHERE charId = @ObjectId";

    // doesCharNameExist. The table's collation makes the comparison ignore case, as the reference's query does.
    private const string NameExistsSql = "SELECT COUNT(*) FROM characters WHERE char_name = @Name";

    // createDb, with the columns it writes. The counters it leaves at zero are written as zero, and power_grade takes its NULL default. A new
    // character's HP and MP are full, so the current values are the maximum ones.
    internal const string InsertSql = """
        INSERT INTO characters (account_name, charId, char_name, level, maxHp, curHp, maxCp, curCp, maxMp, curMp, face, hairStyle, hairColor,
            sex, exp, sp, karma, fame, pvpkills, pkkills, clanid, race, classid, base_class, deletetime, cancraft, title, accesslevel, online,
            isin7sdungeon, clan_privs, wantspeace, newbie, nobless, x, y, z, vitality_points, createDate, lastAccess)
        VALUES (@AccountName, @ObjectId, @Name, @Level, @MaxHp, @MaxHp, @MaxCp, 0, @MaxMp, @MaxMp, @Face, @HairStyle, @HairColor,
            @Sex, 0, 0, 0, 0, 0, 0, 0, @Race, @ClassId, @ClassId, 0, 0, @Title, 0, 0,
            0, 0, 0, 1, 0, @X, @Y, @Z, @VitalityPoints, @CreateDate, @LastAccess)
        """;

    // The items a character carries and wears, read when it enters the world. The order is the object id, so a load is repeatable.
    private const string ListItemsSql = """
        SELECT object_id AS ObjectId, item_id AS ItemId, CAST(count AS SIGNED) AS Count, enchant_level AS EnchantLevel, loc AS Location, loc_data AS Slot
        FROM items
        WHERE owner_id = @OwnerId AND loc IN ('INVENTORY', 'PAPERDOLL')
        ORDER BY object_id
        """;

    // The elemental attributes of a set of items, read with the items themselves.
    private const string ListElementalsSql = """
        SELECT itemId AS ItemId, elemType AS Element, elemValue AS Value
        FROM item_elementals
        WHERE itemId IN @ObjectIds
        ORDER BY itemId, elemType
        """;

    // The items of a warehouse or a freight, which the character keeps while it is out of the world. The location is the table's loc value.
    private const string ListContainerItemsSql = """
        SELECT object_id AS ObjectId, item_id AS ItemId, CAST(count AS SIGNED) AS Count, enchant_level AS EnchantLevel, loc AS Location, loc_data AS Slot
        FROM items
        WHERE owner_id = @OwnerId AND loc = @Location
        ORDER BY object_id
        """;

    // The items of a new character. The enchant level is zero, the custom types are zero, and mana and time take the values of a new item,
    // which are the reference's defaults.
    private const string InsertItemSql = """
        INSERT INTO items (owner_id, object_id, item_id, count, enchant_level, loc, loc_data, custom_type1, custom_type2, mana_left, time)
        VALUES (@OwnerId, @ObjectId, @ItemId, @Count, 0, @Location, @Slot, 0, 0, -1, 0)
        """;

    // The items a character carries and wears are replaced on each save: the carried and worn rows are deleted, then each item is inserted with its enchant
    // level, its place and its slot. The custom types and the mana take the defaults, as they do for a new item. The elemental attributes are replaced with
    // them: the rows of every item the character holds are deleted before the item rows go, so a destroyed item leaves none behind.
    private const string DeleteCarriedItemsSql = "DELETE FROM items WHERE owner_id = @OwnerId AND loc IN ('INVENTORY', 'PAPERDOLL')";

    private const string DeleteCarriedElementalsSql = """
        DELETE FROM item_elementals WHERE itemId IN
            (SELECT object_id FROM items WHERE owner_id = @OwnerId AND loc IN ('INVENTORY', 'PAPERDOLL'))
        """;

    private const string InsertCarriedItemSql = """
        INSERT INTO items (owner_id, object_id, item_id, count, enchant_level, loc, loc_data, custom_type1, custom_type2, mana_left, time)
        VALUES (@OwnerId, @ObjectId, @ItemId, @Count, @EnchantLevel, @Location, @Slot, 0, 0, -1, 0)
        """;

    private const string InsertElementalSql = "INSERT INTO item_elementals (itemId, elemType, elemValue) VALUES (@ItemId, @Element, @Value)";

    // A stored container is replaced on each save, the way the carried and worn items are.
    private const string DeleteContainerItemsSql = "DELETE FROM items WHERE owner_id = @OwnerId AND loc = @Location";

    private const string DeleteContainerElementalsSql = """
        DELETE FROM item_elementals WHERE itemId IN
            (SELECT object_id FROM items WHERE owner_id = @OwnerId AND loc = @Location)
        """;

    // The character's items, and the elemental rows that point at them, are removed with it.
    private const string DeleteCharacterElementalsSql = """
        DELETE FROM item_elementals WHERE itemId IN (SELECT object_id FROM items WHERE owner_id = @ObjectId)
        """;

    // The place and the vitals a character leaves the world with. The position and the counters are the reference's storeCharBase columns, the maxima
    // included: the reference writes them with the current values, since they change with the level and the worn items.
    private const string SaveStateSql = """
        UPDATE characters SET x = @X, y = @Y, z = @Z, curHp = @CurrentHp, curMp = @CurrentMp, curCp = @CurrentCp,
            maxHp = @MaxHp, maxMp = @MaxMp, maxCp = @MaxCp,
            level = @Level, exp = @Exp, sp = @Sp, accesslevel = @AccessLevel, karma = @Karma, pkkills = @PkKills,
            pvpkills = @PvpKills, title = @Title, classid = @ClassId, base_class = @BaseClassId, nobless = @IsNoble
        WHERE charId = @ObjectId
        """;

    private const string FindSummonSql = """
        SELECT summonSkillId AS SummonSkillId, curHp AS CurHp, curMp AS CurMp, `time` AS LifeTimeMs
        FROM character_summons
        WHERE ownerId = @OwnerId
        LIMIT 1
        """;

    private const string DeleteSummonSql = "DELETE FROM character_summons WHERE ownerId = @OwnerId";

    private const string InsertSummonSql = """
        INSERT INTO character_summons (ownerId, summonSkillId, curHp, curMp, `time`)
        VALUES (@OwnerId, @SummonSkillId, @CurHp, @CurMp, @LifeTimeMs)
        """;

    // The skills a character learned. The reference reads and writes them per class index; the port has one class, so the index is zero.
    private const string ListSkillsSql = """
        SELECT skill_id AS SkillId, skill_level AS SkillLevel
        FROM character_skills
        WHERE charId = @OwnerId AND class_index = 0
        ORDER BY skill_id
        """;

    private const string DeleteSkillsSql = "DELETE FROM character_skills WHERE charId = @OwnerId AND class_index = 0";

    // A deleted character loses the skills of every class index, as the reference's GameClient deletion does.
    private const string DeleteCharacterSkillsSql = "DELETE FROM character_skills WHERE charId = @OwnerId";

    private const string InsertSkillSql = """
        INSERT INTO character_skills (charId, skill_id, skill_level, class_index)
        VALUES (@OwnerId, @SkillId, @SkillLevel, 0)
        """;

    // The worn hennas of a character. The reference reads and writes them per class index; the port has one class, so the index is zero.
    private const string ListHennasSql = """
        SELECT slot AS Slot, symbol_id AS SymbolId
        FROM character_hennas
        WHERE charId = @OwnerId AND class_index = 0
        ORDER BY slot
        """;

    // The item reuse delays a character still has running, as the reference's restoreItemReuse reads them.
    private const string ListItemReuseSql = """
        SELECT itemId AS ItemId, itemObjId AS ItemObjectId, reuseDelay AS ReuseDelay, CAST(systime AS SIGNED) AS SystemTime
        FROM character_item_reuse_save
        WHERE charId = @OwnerId
        ORDER BY itemId, itemObjId
        """;

    private const string DeleteItemReuseSql = "DELETE FROM character_item_reuse_save WHERE charId = @OwnerId";

    private const string InsertItemReuseSql = """
        INSERT INTO character_item_reuse_save (charId, itemId, itemObjId, reuseDelay, systime)
        VALUES (@OwnerId, @ItemId, @ItemObjectId, @ReuseDelay, @SystemTime)
        """;

    private const string DeleteHennasSql = "DELETE FROM character_hennas WHERE charId = @OwnerId AND class_index = 0";

    private const string InsertHennaSql = """
        INSERT INTO character_hennas (charId, symbol_id, slot, class_index)
        VALUES (@OwnerId, @SymbolId, @Slot, 0)
        """;

    private const string PaperdollLocation = "PAPERDOLL";
    private const string InventoryLocation = "INVENTORY";

    public IReadOnlyList<CharacterRecord> ListByAccount(string accountName)
    {
        using var connection = connections.Open();
        var rows = connection.Query<CharacterRow>(ListSql, new { AccountName = accountName }).ToList();
        if (rows.Count == 0)
        {
            return [];
        }

        var worn = connection.Query<PaperdollRow>(PaperdollSql, new { OwnerIds = rows.Select(row => row.ObjectId).ToList() })
            .GroupBy(item => item.OwnerId)
            .ToDictionary(group => group.Key, group => group.ToList());
        return rows.Select(row => ToRecord(row, worn.TryGetValue(row.ObjectId, out var items) ? items : [])).ToList();
    }

    public bool NameExists(string name)
    {
        using var connection = connections.Open();
        return connection.ExecuteScalar<long>(NameExistsSql, new { Name = name }) > 0;
    }

    public IReadOnlyList<StoredItem> ListItems(int ownerId)
    {
        using var connection = connections.Open();
        var rows = connection.Query<ItemRow>(ListItemsSql, new { OwnerId = ownerId }).ToList();
        var elementals = ReadElementals(connection, rows.Select(row => row.ObjectId).ToList());
        return rows
            .Select(row => new StoredItem(
                row.ObjectId,
                row.ItemId,
                row.Count,
                row.EnchantLevel ?? 0,
                row.Location == PaperdollLocation ? ItemLocation.Paperdoll : ItemLocation.Inventory,
                row.Slot ?? 0,
                elementals.GetValueOrDefault(row.ObjectId)))
            .ToList();
    }

    public IReadOnlyList<StoredItem> ListContainerItems(int ownerId, ItemLocation location)
    {
        using var connection = connections.Open();
        var rows = connection.Query<ItemRow>(ListContainerItemsSql, new { OwnerId = ownerId, Location = LocationName(location) }).ToList();
        var elementals = ReadElementals(connection, rows.Select(row => row.ObjectId).ToList());
        return rows
            .Select(row => new StoredItem(
                row.ObjectId,
                row.ItemId,
                row.Count,
                row.EnchantLevel ?? 0,
                location,
                row.Slot ?? 0,
                elementals.GetValueOrDefault(row.ObjectId)))
            .ToList();
    }

    /// <summary>The elemental rows of a set of items, grouped by the item's object id. No item means no query.</summary>
    private static Dictionary<int, List<StoredElement>> ReadElementals(System.Data.IDbConnection connection, List<int> objectIds)
    {
        if (objectIds.Count == 0)
        {
            return [];
        }

        return connection.Query<ElementalRow>(ListElementalsSql, new { ObjectIds = objectIds })
            .GroupBy(row => row.ItemId)
            .ToDictionary(group => group.Key, group => group.Select(row => new StoredElement(row.Element, row.Value)).ToList());
    }

    /// <summary>Replaces the stored items of a warehouse or a freight in one transaction, as the carried items are replaced.</summary>
    public void SaveContainerItems(int ownerId, ItemLocation location, IReadOnlyList<StoredItem> items)
    {
        using var connection = connections.Open();
        using var transaction = connection.BeginTransaction();
        connection.Execute(DeleteContainerElementalsSql, new { OwnerId = ownerId, Location = LocationName(location) }, transaction);
        connection.Execute(DeleteContainerItemsSql, new { OwnerId = ownerId, Location = LocationName(location) }, transaction);
        foreach (var item in items)
        {
            connection.Execute(InsertCarriedItemSql, new
            {
                OwnerId = ownerId,
                item.ObjectId,
                item.ItemId,
                item.Count,
                item.EnchantLevel,
                Location = LocationName(location),
                item.Slot,
            }, transaction);
            InsertElementals(connection, transaction, item);
        }

        transaction.Commit();
    }

    public void SaveState(CharacterState state)
    {
        using var connection = connections.Open();
        connection.Execute(SaveStateSql, new
        {
            ObjectId = state.ObjectId,
            X = state.X,
            Y = state.Y,
            Z = state.Z,
            CurrentHp = (int)Math.Round(state.CurrentHp),
            CurrentMp = (int)Math.Round(state.CurrentMp),
            CurrentCp = (int)Math.Round(state.CurrentCp),
            MaxHp = state.MaxHp,
            MaxMp = state.MaxMp,
            MaxCp = state.MaxCp,
            Level = state.Level,
            Exp = state.Exp,
            Sp = state.Sp,
            AccessLevel = state.AccessLevel,
            Karma = state.Karma,
            PkKills = state.PkKills,
            PvpKills = state.PvpKills,
            Title = state.Title,
            ClassId = state.ClassId,
            BaseClassId = state.BaseClassId,
            IsNoble = state.IsNoble,
        });
    }

    /// <summary>Writes the elemental rows of an item that has just been inserted.</summary>
    private static void InsertElementals(System.Data.IDbConnection connection, System.Data.IDbTransaction transaction, StoredItem item)
    {
        foreach (var elemental in item.Elements)
        {
            connection.Execute(InsertElementalSql, new { ItemId = item.ObjectId, elemental.Element, elemental.Value }, transaction);
        }
    }

    /// <summary>
    /// Replaces the carried and worn items of a character, in one transaction: the old rows are deleted and the new ones inserted, so a failed insert leaves
    /// the character with the rows it had. The elemental attributes of the retired rows are deleted with them, and the new items' attributes are written after
    /// each item.
    /// </summary>
    public void SaveItems(int ownerId, IReadOnlyList<StoredItem> items)
    {
        using var connection = connections.Open();
        using var transaction = connection.BeginTransaction();
        connection.Execute(DeleteCarriedElementalsSql, new { OwnerId = ownerId }, transaction);
        connection.Execute(DeleteCarriedItemsSql, new { OwnerId = ownerId }, transaction);
        foreach (var item in items)
        {
            connection.Execute(InsertCarriedItemSql, new
            {
                OwnerId = ownerId,
                item.ObjectId,
                item.ItemId,
                item.Count,
                item.EnchantLevel,
                Location = item.Location == ItemLocation.Paperdoll ? PaperdollLocation : InventoryLocation,
                item.Slot,
            }, transaction);
            InsertElementals(connection, transaction, item);
        }

        transaction.Commit();
    }

    public IReadOnlyList<StoredSkill> ListSkills(int ownerId)
    {
        using var connection = connections.Open();
        return connection.Query<SkillRow>(ListSkillsSql, new { OwnerId = ownerId })
            .Select(row => new StoredSkill(row.SkillId, row.SkillLevel))
            .ToList();
    }

    /// <summary>Replaces the learned skills of a character, in one transaction, as the hennas are replaced.</summary>
    public void SaveSkills(int ownerId, IReadOnlyList<StoredSkill> skills)
    {
        using var connection = connections.Open();
        using var transaction = connection.BeginTransaction();
        connection.Execute(DeleteSkillsSql, new { OwnerId = ownerId }, transaction);
        foreach (var skill in skills)
        {
            connection.Execute(InsertSkillSql, new { OwnerId = ownerId, skill.SkillId, skill.SkillLevel }, transaction);
        }

        transaction.Commit();
    }

    public IReadOnlyList<StoredHenna> ListHennas(int ownerId)
    {
        using var connection = connections.Open();
        return connection.Query<HennaRow>(ListHennasSql, new { OwnerId = ownerId })
            .Select(row => new StoredHenna(row.Slot, row.SymbolId))
            .ToList();
    }

    /// <summary>Replaces the worn hennas of a character, in one transaction, as the items are replaced.</summary>
    public void SaveHennas(int ownerId, IReadOnlyList<StoredHenna> hennas)
    {
        using var connection = connections.Open();
        using var transaction = connection.BeginTransaction();
        connection.Execute(DeleteHennasSql, new { OwnerId = ownerId }, transaction);
        foreach (var henna in hennas)
        {
            connection.Execute(InsertHennaSql, new { OwnerId = ownerId, henna.SymbolId, henna.Slot }, transaction);
        }

        transaction.Commit();
    }

    /// <summary>The row and the items of a new character, in one transaction: a failed item leaves no row behind.</summary>
    public void Create(NewCharacter character)
    {
        using var connection = connections.Open();
        using var transaction = connection.BeginTransaction();
        connection.Execute(InsertSql, new
        {
            character.AccountName,
            character.ObjectId,
            character.Name,
            character.Level,
            character.MaxHp,
            character.MaxMp,
            character.MaxCp,
            character.Face,
            character.HairStyle,
            character.HairColor,
            character.Sex,
            Race = (int)character.Race,
            character.ClassId,
            character.Title,
            character.X,
            character.Y,
            character.Z,
            character.VitalityPoints,
            character.CreateDate,
            character.LastAccess,
        }, transaction);
        foreach (var item in character.Items)
        {
            connection.Execute(InsertItemSql, new
            {
                OwnerId = character.ObjectId,
                item.ObjectId,
                item.ItemId,
                item.Count,
                Location = item.Location == ItemLocation.Paperdoll ? PaperdollLocation : InventoryLocation,
                item.Slot,
            }, transaction);
        }

        transaction.Commit();
    }

    public void SetDeleteTime(int objectId, long deleteTime)
    {
        using var connection = connections.Open();
        connection.Execute(SetDeleteTimeSql, new { ObjectId = objectId, DeleteTime = deleteTime });
    }

    public void Delete(int objectId)
    {
        using var connection = connections.Open();
        using var transaction = connection.BeginTransaction();
        connection.Execute(DeleteCharacterElementalsSql, new { ObjectId = objectId }, transaction);
        connection.Execute(DeleteItemsSql, new { ObjectId = objectId }, transaction);
        connection.Execute(DeleteCharacterSkillsSql, new { OwnerId = objectId }, transaction);
        connection.Execute(DeleteHennasSql, new { OwnerId = objectId }, transaction);
        connection.Execute(DeleteSummonSql, new { OwnerId = objectId }, transaction);
        connection.Execute(DeleteItemReuseSql, new { OwnerId = objectId }, transaction);
        connection.Execute(DeleteCharacterSql, new { ObjectId = objectId }, transaction);
        transaction.Commit();
    }

    public StoredSummon? FindSummon(int ownerId)
    {
        using var connection = connections.Open();
        var row = connection.QueryFirstOrDefault<SummonRow>(FindSummonSql, new { OwnerId = ownerId });
        return row is null ? null : new StoredSummon(row.SummonSkillId, row.CurHp ?? 0, row.CurMp ?? 0, row.LifeTimeMs);
    }

    /// <summary>The stored servitor of a character is replaced in one transaction, so a failed insert leaves the row it had.</summary>
    public void SaveSummon(int ownerId, StoredSummon summon)
    {
        using var connection = connections.Open();
        using var transaction = connection.BeginTransaction();
        connection.Execute(DeleteSummonSql, new { OwnerId = ownerId }, transaction);
        connection.Execute(InsertSummonSql, new
        {
            OwnerId = ownerId,
            summon.SummonSkillId,
            summon.CurHp,
            summon.CurMp,
            summon.LifeTimeMs,
        }, transaction);
        transaction.Commit();
    }

    public void RemoveSummon(int ownerId)
    {
        using var connection = connections.Open();
        connection.Execute(DeleteSummonSql, new { OwnerId = ownerId });
    }

    public IReadOnlyList<StoredItemReuse> ListItemReuse(int ownerId)
    {
        using var connection = connections.Open();
        return connection.Query<StoredItemReuse>(ListItemReuseSql, new { OwnerId = ownerId }).ToList();
    }

    /// <summary>Replaces the item reuse delays of a character in one transaction, as the hennas are replaced.</summary>
    public void SaveItemReuse(int ownerId, IReadOnlyList<StoredItemReuse> stamps)
    {
        using var connection = connections.Open();
        using var transaction = connection.BeginTransaction();
        connection.Execute(DeleteItemReuseSql, new { OwnerId = ownerId }, transaction);
        foreach (var stamp in stamps)
        {
            connection.Execute(InsertItemReuseSql, new
            {
                OwnerId = ownerId,
                stamp.ItemId,
                stamp.ItemObjectId,
                stamp.ReuseDelay,
                stamp.SystemTime,
            }, transaction);
        }

        transaction.Commit();
    }

    /// <summary>The <c>loc</c> value of a location, which is the enum's name.</summary>
    private static string LocationName(ItemLocation location) => location switch
    {
        ItemLocation.Inventory => InventoryLocation,
        ItemLocation.Paperdoll => PaperdollLocation,
        ItemLocation.Warehouse => "WAREHOUSE",
        ItemLocation.Freight => "FREIGHT",
        ItemLocation.Refund => "REFUND",
        _ => throw new ArgumentOutOfRangeException(nameof(location), location, "The item location is not one the item table knows."),
    };

    private static CharacterRecord ToRecord(CharacterRow row, IReadOnlyList<PaperdollRow> worn)    {
        var raceId = row.RaceId ?? 0;
        if (!Enum.IsDefined((Race)raceId))
        {
            throw new InvalidDataException($"Character {row.ObjectId} has race {raceId}, which is not a race of this port.");
        }

        var paperdoll = new Dictionary<int, int>();
        var weaponEnchant = 0;
        foreach (var item in worn.Where(item => item.Slot is not null && item.ItemId is not null))
        {
            paperdoll[item.Slot!.Value] = item.ItemId!.Value;
            if (item.Slot == Paperdoll.RightHand)
            {
                weaponEnchant = item.EnchantLevel ?? 0;
            }
        }

        return new CharacterRecord
        {
            ObjectId = row.ObjectId,
            Name = row.Name ?? string.Empty,
            AccountName = row.AccountName ?? string.Empty,
            Race = (Race)raceId,
            ClassId = row.ClassId ?? 0,
            BaseClassId = row.BaseClassId ?? 0,
            Sex = row.Sex ?? 0,
            Face = row.Face ?? 0,
            HairStyle = row.HairStyle ?? 0,
            HairColor = row.HairColor ?? 0,
            Level = row.Level ?? 0,
            Exp = row.Exp ?? 0,
            Sp = row.Sp,
            VitalityPoints = row.VitalityPoints,
            MaxHp = row.MaxHp ?? 0,
            CurrentHp = row.CurrentHp ?? 0,
            MaxMp = row.MaxMp ?? 0,
            CurrentMp = row.CurrentMp ?? 0,
            MaxCp = row.MaxCp ?? 0,
            CurrentCp = row.CurrentCp ?? 0,
            Karma = row.Karma ?? 0,
            PkKills = row.PkKills ?? 0,
            PvpKills = row.PvpKills ?? 0,
            ClanId = row.ClanId ?? 0,
            X = row.X ?? 0,
            Y = row.Y ?? 0,
            Z = row.Z ?? 0,
            AccessLevel = row.AccessLevel ?? 0,
            DeleteTime = row.DeleteTime,
            LastAccess = row.LastAccess,
            Title = row.Title ?? string.Empty,
            IsNoble = row.IsNoble != 0,
            WeaponEnchant = weaponEnchant,
            Paperdoll = paperdoll,
        };
    }

    /// <summary>One row of the selection query. Dapper fills the properties by the aliases in <see cref="ListSql"/>.</summary>
    private sealed class CharacterRow
    {
        public int ObjectId { get; set; }

        public int IsNoble { get; set; }

        public string? Name { get; set; }

        public string? AccountName { get; set; }

        public int? RaceId { get; set; }

        public int? ClassId { get; set; }

        public int? BaseClassId { get; set; }

        public int? Sex { get; set; }

        public int? Face { get; set; }

        public int? HairStyle { get; set; }

        public int? HairColor { get; set; }

        public int? Level { get; set; }

        public long? Exp { get; set; }

        public long Sp { get; set; }

        public int VitalityPoints { get; set; }

        public int? MaxHp { get; set; }

        public int? CurrentHp { get; set; }

        public int? MaxMp { get; set; }

        public int? CurrentMp { get; set; }

        public int? MaxCp { get; set; }

        public int? CurrentCp { get; set; }

        public int? Karma { get; set; }

        public int? PkKills { get; set; }

        public int? PvpKills { get; set; }

        public int? ClanId { get; set; }

        public int? X { get; set; }

        public int? Y { get; set; }

        public int? Z { get; set; }

        public int? AccessLevel { get; set; }

        public long DeleteTime { get; set; }

        public long LastAccess { get; set; }

        public string? Title { get; set; }
    }

    /// <summary>One worn item. The slot and the item id are nullable in the table, so both are checked before use.</summary>
    private sealed class PaperdollRow
    {
        public int OwnerId { get; set; }

        public int? Slot { get; set; }

        public int? ItemId { get; set; }

        public int? EnchantLevel { get; set; }
    }

    /// <summary>One item row of the character's items. The count is read as a signed number, because the column is unsigned.</summary>
    private sealed class ItemRow
    {
        public int ObjectId { get; set; }

        public int ItemId { get; set; }

        public long Count { get; set; }

        public int? EnchantLevel { get; set; }

        public string? Location { get; set; }

        public int? Slot { get; set; }
    }

    /// <summary>One elemental attribute row of an item's <c>item_elementals</c> rows.</summary>
    private sealed class ElementalRow
    {
        public int ItemId { get; set; }

        public int Element { get; set; }

        public int Value { get; set; }
    }

    /// <summary>One skill of the character's <c>character_skills</c> rows.</summary>
    private sealed class SkillRow
    {
        public int SkillId { get; set; }

        public int SkillLevel { get; set; }
    }

    /// <summary>One worn henna of the character's <c>character_hennas</c> rows.</summary>
    private sealed class HennaRow
    {
        public int Slot { get; set; }

        public int SymbolId { get; set; }
    }

    /// <summary>The stored servitor of a character: its skill, its vitals and its time.</summary>
    private sealed class SummonRow
    {
        public int SummonSkillId { get; set; }

        public int? CurHp { get; set; }

        public int? CurMp { get; set; }

        public int LifeTimeMs { get; set; }
    }
}
