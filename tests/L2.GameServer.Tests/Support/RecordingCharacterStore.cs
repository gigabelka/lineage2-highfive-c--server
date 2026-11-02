using L2.GameServer.Characters;
using L2.GameServer.Items;

namespace L2.GameServer.Tests.Support;

/// <summary>An in-memory character table that records the removals, the deletion times, the inserts and the saves it is asked for.</summary>
internal sealed class RecordingCharacterStore(params CharacterRecord[] characters) : ICharacterStore
{
    private readonly List<CharacterRecord> _rows = [.. characters];
    private readonly Dictionary<int, List<StoredItem>> _items = [];
    private readonly Dictionary<(int OwnerId, ItemLocation Location), List<StoredItem>> _containers = [];
    private readonly Dictionary<int, List<StoredSkill>> _skills = [];
    private readonly Dictionary<int, List<StoredHenna>> _hennas = [];
    private readonly Dictionary<int, List<StoredItemReuse>> _itemReuse = [];

    public Dictionary<int, StoredSummon> Summons { get; } = [];

    public List<int> Deleted { get; } = [];

    public Dictionary<int, long> DeleteTimes { get; } = [];

    public List<NewCharacter> Created { get; } = [];

    public List<CharacterState> Saved { get; } = [];

    /// <summary>When set, every insert throws, as a database that refuses the row does.</summary>
    public bool FailInserts { get; set; }

    /// <summary>When set, every read throws, as a database that went away does.</summary>
    public bool FailReads { get; set; }

    public IReadOnlyList<CharacterRecord> ListByAccount(string accountName)
    {
        ThrowIfReadsFail();
        return _rows.Where(row => row.AccountName == accountName).ToList();
    }

    public IReadOnlyList<StoredItem> ListItems(int ownerId)
    {
        ThrowIfReadsFail();
        return _items.GetValueOrDefault(ownerId) ?? [];
    }

    public void SaveState(CharacterState state) => Saved.Add(state);

    public void SaveItems(int ownerId, IReadOnlyList<StoredItem> items) => _items[ownerId] = [.. items];

    public IReadOnlyList<StoredItem> ListContainerItems(int ownerId, ItemLocation location)
    {
        ThrowIfReadsFail();
        return _containers.GetValueOrDefault((ownerId, location)) ?? [];
    }

    public void SaveContainerItems(int ownerId, ItemLocation location, IReadOnlyList<StoredItem> items) =>
        _containers[(ownerId, location)] = [.. items];

    /// <summary>The items the given character starts with in a warehouse or a freight, keyed by owner and location.</summary>
    public RecordingCharacterStore WithContainerItems(int ownerId, ItemLocation location, params StoredItem[] items)
    {
        _containers[(ownerId, location)] = [.. items];
        return this;
    }

    /// <summary>The items the given character starts with, as the item table would hold them.</summary>
    public RecordingCharacterStore WithItems(int ownerId, params StoredItem[] items)
    {
        _items[ownerId] = [.. items];
        return this;
    }

    /// <summary>The stored container of a character as the last save wrote it, or null when the store holds none.</summary>
    public IReadOnlyList<StoredItem>? StoredContainer(int ownerId, ItemLocation location) =>
        _containers.TryGetValue((ownerId, location), out var items) ? items : null;

    /// <summary>The skills the given character starts with, as the table would hold them.</summary>
    public RecordingCharacterStore WithSkills(int ownerId, params StoredSkill[] skills)
    {
        _skills[ownerId] = [.. skills];
        return this;
    }

    /// <summary>The learned skills the store holds for a character, as the last save wrote them.</summary>
    public IReadOnlyList<StoredSkill> SkillsOf(int ownerId) => _skills.GetValueOrDefault(ownerId) ?? [];

    public IReadOnlyList<StoredSkill> ListSkills(int ownerId)
    {
        ThrowIfReadsFail();
        return SkillsOf(ownerId);
    }

    public void SaveSkills(int ownerId, IReadOnlyList<StoredSkill> skills) => _skills[ownerId] = [.. skills];

    public IReadOnlyList<StoredHenna> ListHennas(int ownerId)
    {
        ThrowIfReadsFail();
        return _hennas.GetValueOrDefault(ownerId) ?? [];
    }

    public void SaveHennas(int ownerId, IReadOnlyList<StoredHenna> hennas) => _hennas[ownerId] = [.. hennas];

    public StoredSummon? FindSummon(int ownerId) => Summons.GetValueOrDefault(ownerId);

    public void SaveSummon(int ownerId, StoredSummon summon) => Summons[ownerId] = summon;

    public void RemoveSummon(int ownerId) => Summons.Remove(ownerId);

    /// <summary>The item reuse delays a character starts with, as the table would hold them.</summary>
    public RecordingCharacterStore WithItemReuse(int ownerId, params StoredItemReuse[] stamps)
    {
        _itemReuse[ownerId] = [.. stamps];
        return this;
    }

    /// <summary>The item reuse delays the store holds for a character, as the last save wrote them.</summary>
    public IReadOnlyList<StoredItemReuse> ItemReuseOf(int ownerId) => _itemReuse.GetValueOrDefault(ownerId) ?? [];

    public IReadOnlyList<StoredItemReuse> ListItemReuse(int ownerId)
    {
        ThrowIfReadsFail();
        return ItemReuseOf(ownerId);
    }

    public void SaveItemReuse(int ownerId, IReadOnlyList<StoredItemReuse> stamps) => _itemReuse[ownerId] = [.. stamps];

    public bool NameExists(string name)
    {
        ThrowIfReadsFail();
        return _rows.Any(row => string.Equals(row.Name, name, StringComparison.OrdinalIgnoreCase));
    }

    private void ThrowIfReadsFail()
    {
        if (FailReads)
        {
            throw new InvalidOperationException("The database is not reachable.");
        }
    }

    public void Create(NewCharacter character)
    {
        if (FailInserts)
        {
            throw new InvalidOperationException("The insert was refused.");
        }

        Created.Add(character);
        _rows.Add(CharacterRecords.FromNew(character));
        _items[character.ObjectId] = character.Items
            .Select(item => new StoredItem(item.ObjectId, item.ItemId, item.Count, 0, item.Location, item.Slot))
            .ToList();
    }

    public void SetDeleteTime(int objectId, long deleteTime)
    {
        DeleteTimes[objectId] = deleteTime;
        var index = _rows.FindIndex(row => row.ObjectId == objectId);
        if (index >= 0)
        {
            _rows[index] = _rows[index] with { DeleteTime = deleteTime };
        }
    }

    public void Delete(int objectId)
    {
        Deleted.Add(objectId);
        Summons.Remove(objectId);
        _hennas.Remove(objectId);
        _itemReuse.Remove(objectId);
        foreach (var key in _containers.Keys.Where(key => key.OwnerId == objectId).ToList())
        {
            _containers.Remove(key);
        }

        _rows.RemoveAll(row => row.ObjectId == objectId);
    }
}

/// <summary>Builds the character rows the tests need, with the defaults of a fresh Human Fighter at the sandbox point.</summary>
internal static class CharacterRecords
{
    public static CharacterRecord Create(
        int objectId,
        string name,
        string account = "alice",
        int classId = 0,
        int level = 1,
        long lastAccess = 0,
        long deleteTime = 0,
        int accessLevel = 0,
        int karma = 0,
        int clanId = 0) => new()
    {
        ObjectId = objectId,
        Name = name,
        AccountName = account,
        Race = L2.GameServer.Data.Race.Human,
        ClassId = classId,
        BaseClassId = classId,
        Sex = 0,
        Face = 0,
        HairStyle = 0,
        HairColor = 0,
        Level = level,
        Exp = 0,
        Sp = 0,
        VitalityPoints = 0,
        MaxHp = 100,
        CurrentHp = 100,
        MaxMp = 50,
        CurrentMp = 50,
        MaxCp = 60,
        CurrentCp = 60,
        Karma = karma,
        PkKills = 0,
        PvpKills = 0,
        ClanId = clanId,
        X = 82512,
        Y = 148649,
        Z = -3495,
        AccessLevel = accessLevel,
        DeleteTime = deleteTime,
        LastAccess = lastAccess,
        Title = string.Empty,
        WeaponEnchant = 0,
        Paperdoll = new Dictionary<int, int>(),
    };

    /// <summary>The row a store holds after an insert of <paramref name="character"/>, as the selection would read it back.</summary>
    public static CharacterRecord FromNew(NewCharacter character) => new()
    {
        ObjectId = character.ObjectId,
        Name = character.Name,
        AccountName = character.AccountName,
        Race = character.Race,
        ClassId = character.ClassId,
        BaseClassId = character.ClassId,
        Sex = character.Sex,
        Face = character.Face,
        HairStyle = character.HairStyle,
        HairColor = character.HairColor,
        Level = character.Level,
        Exp = 0,
        Sp = 0,
        VitalityPoints = character.VitalityPoints,
        MaxHp = character.MaxHp,
        CurrentHp = character.MaxHp,
        MaxMp = character.MaxMp,
        CurrentMp = character.MaxMp,
        MaxCp = character.MaxCp,
        CurrentCp = 0,
        Karma = 0,
        PkKills = 0,
        PvpKills = 0,
        ClanId = 0,
        X = character.X,
        Y = character.Y,
        Z = character.Z,
        AccessLevel = 0,
        DeleteTime = 0,
        LastAccess = character.LastAccess,
        Title = character.Title,
        WeaponEnchant = 0,
        Paperdoll = new Dictionary<int, int>(),
    };
}
