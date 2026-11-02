using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Items;

namespace L2.Integration.Tests.GameServer.Support;

/// <summary>
/// An in-memory character table. It records what the game asks it to remove, the deletion times it sets and the states it saves, so a test can check
/// the effect of a packet. The rows are read from a worker thread, so every access takes the lock.
/// </summary>
internal sealed class FakeCharacterStore(params CharacterRecord[] characters) : ICharacterStore
{
    private readonly object _lock = new();
    private readonly List<CharacterRecord> _rows = [.. characters];
    private readonly List<int> _deleted = [];
    private readonly Dictionary<int, long> _deleteTimes = [];
    private readonly List<NewCharacter> _created = [];
    private readonly Dictionary<int, List<StoredItem>> _items = [];
    private readonly Dictionary<(int OwnerId, ItemLocation Location), List<StoredItem>> _containers = [];
    private readonly List<CharacterState> _saved = [];
    private readonly Dictionary<int, StoredSummon> _summons = [];
    private readonly Dictionary<int, List<StoredSkill>> _skills = [];
    private readonly Dictionary<int, List<StoredHenna>> _hennas = [];
    private readonly Dictionary<int, List<StoredItemReuse>> _itemReuse = [];

    /// <summary>When set, every read of the items throws, as a table that cannot be read does. Set it before the client asks.</summary>
    public bool FailItemReads { get; set; }

    /// <summary>The items the given characters start with, keyed by owner. A test adds the items of a character that exists before it runs.</summary>
    public FakeCharacterStore WithItems(int ownerId, params StoredItem[] items)
    {
        lock (_lock)
        {
            _items[ownerId] = [.. items];
        }

        return this;
    }

    public IReadOnlyList<CharacterState> Saved
    {
        get
        {
            lock (_lock)
            {
                return _saved.ToList();
            }
        }
    }

    public IReadOnlyList<StoredItem> ListItems(int ownerId)
    {
        lock (_lock)
        {
            if (FailItemReads)
            {
                throw new InvalidOperationException("The items cannot be read.");
            }

            return _items.GetValueOrDefault(ownerId) ?? [];
        }
    }

    /// <summary>The items the given character keeps in a warehouse or a freight, keyed by owner and location.</summary>
    public FakeCharacterStore WithContainerItems(int ownerId, ItemLocation location, params StoredItem[] items)
    {
        lock (_lock)
        {
            _containers[(ownerId, location)] = [.. items];
        }

        return this;
    }

    /// <summary>The stored container of a character, as the last save wrote it, or null when the store holds none.</summary>
    public IReadOnlyList<StoredItem>? StoredContainer(int ownerId, ItemLocation location)
    {
        lock (_lock)
        {
            return _containers.TryGetValue((ownerId, location), out var items) ? [.. items] : null;
        }
    }

    public IReadOnlyList<StoredItem> ListContainerItems(int ownerId, ItemLocation location)
    {
        lock (_lock)
        {
            if (FailItemReads)
            {
                throw new InvalidOperationException("The items cannot be read.");
            }

            return _containers.GetValueOrDefault((ownerId, location)) ?? [];
        }
    }

    public void SaveContainerItems(int ownerId, ItemLocation location, IReadOnlyList<StoredItem> items)
    {
        lock (_lock)
        {
            _containers[(ownerId, location)] = [.. items];
        }
    }

    public void SaveState(CharacterState state)
    {
        lock (_lock)
        {
            _saved.Add(state);
        }
    }

    public void SaveItems(int ownerId, IReadOnlyList<StoredItem> items)
    {
        lock (_lock)
        {
            _items[ownerId] = [.. items];
        }
    }

    /// <summary>The worn hennas the given character starts with, keyed by owner.</summary>
    public FakeCharacterStore WithHennas(int ownerId, params StoredHenna[] hennas)
    {
        lock (_lock)
        {
            _hennas[ownerId] = [.. hennas];
        }

        return this;
    }

    /// <summary>The servitor a character has stored, keyed by owner. A test stores one before it runs, to see what the bridge does with it.</summary>
    public FakeCharacterStore WithSummon(int ownerId, StoredSummon summon)
    {
        lock (_lock)
        {
            _summons[ownerId] = summon;
        }

        return this;
    }

    /// <summary>The servitor the store holds for a character, or null when it holds none.</summary>
    public StoredSummon? SummonOf(int ownerId)
    {
        lock (_lock)
        {
            return _summons.GetValueOrDefault(ownerId);
        }
    }

    /// <summary>The skills the given character starts with, keyed by owner.</summary>
    public FakeCharacterStore WithSkills(int ownerId, params StoredSkill[] skills)
    {
        lock (_lock)
        {
            _skills[ownerId] = [.. skills];
        }

        return this;
    }

    /// <summary>The learned skills the store holds for a character, as the last save wrote them.</summary>
    public IReadOnlyList<StoredSkill> SkillsOf(int ownerId)
    {
        lock (_lock)
        {
            return _skills.GetValueOrDefault(ownerId) ?? [];
        }
    }

    public IReadOnlyList<StoredSkill> ListSkills(int ownerId)
    {
        lock (_lock)
        {
            if (FailItemReads)
            {
                throw new InvalidOperationException("The skills cannot be read.");
            }

            return _skills.GetValueOrDefault(ownerId) ?? [];
        }
    }

    public void SaveSkills(int ownerId, IReadOnlyList<StoredSkill> skills)
    {
        lock (_lock)
        {
            _skills[ownerId] = [.. skills];
        }
    }

    public IReadOnlyList<StoredHenna> ListHennas(int ownerId)
    {
        lock (_lock)
        {
            if (FailItemReads)
            {
                throw new InvalidOperationException("The hennas cannot be read.");
            }

            return _hennas.GetValueOrDefault(ownerId) ?? [];
        }
    }

    public void SaveHennas(int ownerId, IReadOnlyList<StoredHenna> hennas)
    {
        lock (_lock)
        {
            _hennas[ownerId] = [.. hennas];
        }
    }

    public StoredSummon? FindSummon(int ownerId) => SummonOf(ownerId);

    /// <summary>The item reuse delays the given character starts with, keyed by owner.</summary>
    public FakeCharacterStore WithItemReuse(int ownerId, params StoredItemReuse[] stamps)
    {
        lock (_lock)
        {
            _itemReuse[ownerId] = [.. stamps];
        }

        return this;
    }

    /// <summary>The item reuse delays the store holds for a character.</summary>
    public IReadOnlyList<StoredItemReuse> ItemReuseOf(int ownerId)
    {
        lock (_lock)
        {
            return _itemReuse.GetValueOrDefault(ownerId) ?? [];
        }
    }

    public IReadOnlyList<StoredItemReuse> ListItemReuse(int ownerId) => ItemReuseOf(ownerId);

    public void SaveItemReuse(int ownerId, IReadOnlyList<StoredItemReuse> stamps)
    {
        lock (_lock)
        {
            _itemReuse[ownerId] = [.. stamps];
        }
    }

    public void SaveSummon(int ownerId, StoredSummon summon)
    {
        lock (_lock)
        {
            _summons[ownerId] = summon;
        }
    }

    public void RemoveSummon(int ownerId)
    {
        lock (_lock)
        {
            _summons.Remove(ownerId);
        }
    }

    public IReadOnlyList<int> Deleted
    {
        get
        {
            lock (_lock)
            {
                return _deleted.ToList();
            }
        }
    }

    public IReadOnlyDictionary<int, long> DeleteTimes
    {
        get
        {
            lock (_lock)
            {
                return new Dictionary<int, long>(_deleteTimes);
            }
        }
    }

    public IReadOnlyList<CharacterRecord> ListByAccount(string accountName)
    {
        lock (_lock)
        {
            return _rows.Where(row => row.AccountName == accountName).ToList();
        }
    }

    public IReadOnlyList<NewCharacter> Created
    {
        get
        {
            lock (_lock)
            {
                return _created.ToList();
            }
        }
    }

    public bool NameExists(string name)
    {
        lock (_lock)
        {
            return _rows.Any(row => string.Equals(row.Name, name, StringComparison.OrdinalIgnoreCase));
        }
    }

    public void Create(NewCharacter character)
    {
        lock (_lock)
        {
            _created.Add(character);
            _rows.Add(CharacterRows.FromNew(character));
            _items[character.ObjectId] = character.Items
                .Select(item => new StoredItem(item.ObjectId, item.ItemId, item.Count, 0, item.Location, item.Slot))
                .ToList();
        }
    }

    public void SetDeleteTime(int objectId, long deleteTime)
    {
        lock (_lock)
        {
            _deleteTimes[objectId] = deleteTime;
            var index = _rows.FindIndex(row => row.ObjectId == objectId);
            if (index >= 0)
            {
                _rows[index] = _rows[index] with { DeleteTime = deleteTime };
            }
        }
    }

    public void Delete(int objectId)
    {
        lock (_lock)
        {
            _deleted.Add(objectId);
            _skills.Remove(objectId);
            _hennas.Remove(objectId);
            foreach (var key in _containers.Keys.Where(key => key.OwnerId == objectId).ToList())
            {
                _containers.Remove(key);
            }

            _rows.RemoveAll(row => row.ObjectId == objectId);
        }
    }
}

/// <summary>A character table whose every read fails, as a database that went away does.</summary>
internal sealed class FailingCharacterStore : ICharacterStore
{
    public IReadOnlyList<CharacterRecord> ListByAccount(string accountName) =>
        throw new InvalidOperationException("The database is not reachable.");

    public IReadOnlyList<StoredItem> ListItems(int ownerId) =>
        throw new InvalidOperationException("The database is not reachable.");

    public IReadOnlyList<StoredItem> ListContainerItems(int ownerId, ItemLocation location) =>
        throw new InvalidOperationException("The database is not reachable.");

    public void SaveContainerItems(int ownerId, ItemLocation location, IReadOnlyList<StoredItem> items) =>
        throw new InvalidOperationException("The database is not reachable.");

    public void SaveState(CharacterState state) =>
        throw new InvalidOperationException("The database is not reachable.");

    public void SaveItems(int ownerId, IReadOnlyList<StoredItem> items) =>
        throw new InvalidOperationException("The database is not reachable.");

    public IReadOnlyList<StoredSkill> ListSkills(int ownerId) =>
        throw new InvalidOperationException("The database is not reachable.");

    public void SaveSkills(int ownerId, IReadOnlyList<StoredSkill> skills) =>
        throw new InvalidOperationException("The database is not reachable.");

    public IReadOnlyList<StoredHenna> ListHennas(int ownerId) =>
        throw new InvalidOperationException("The database is not reachable.");

    public void SaveHennas(int ownerId, IReadOnlyList<StoredHenna> hennas) =>
        throw new InvalidOperationException("The database is not reachable.");

    public StoredSummon? FindSummon(int ownerId) =>
        throw new InvalidOperationException("The database is not reachable.");

    public void SaveSummon(int ownerId, StoredSummon summon) =>
        throw new InvalidOperationException("The database is not reachable.");

    public void RemoveSummon(int ownerId) =>
        throw new InvalidOperationException("The database is not reachable.");

    public IReadOnlyList<StoredItemReuse> ListItemReuse(int ownerId) =>
        throw new InvalidOperationException("The database is not reachable.");

    public void SaveItemReuse(int ownerId, IReadOnlyList<StoredItemReuse> stamps) =>
        throw new InvalidOperationException("The database is not reachable.");

    public bool NameExists(string name) =>
        throw new InvalidOperationException("The database is not reachable.");

    public void SetDeleteTime(int objectId, long deleteTime) =>
        throw new InvalidOperationException("The database is not reachable.");

    public void Create(NewCharacter character) =>
        throw new InvalidOperationException("The database is not reachable.");

    public void Delete(int objectId) =>
        throw new InvalidOperationException("The database is not reachable.");
}

/// <summary>Builds the character rows the tests use: a Human Fighter at the sandbox point unless the test changes a field.</summary>
internal static class CharacterRows
{
    public static CharacterRecord Create(
        int objectId,
        string name,
        string account = "alice",
        Race race = Race.Human,
        int classId = 0,
        int level = 1,
        long lastAccess = 0,
        long deleteTime = 0,
        int accessLevel = 0,
        IReadOnlyDictionary<int, int>? paperdoll = null) => new()
    {
        ObjectId = objectId,
        Name = name,
        AccountName = account,
        Race = race,
        ClassId = classId,
        BaseClassId = classId,
        Sex = 0,
        Face = 1,
        HairStyle = 2,
        HairColor = 3,
        Level = level,
        Exp = 0,
        Sp = 0,
        VitalityPoints = 0,
        MaxHp = 100,
        CurrentHp = 90,
        MaxMp = 50,
        CurrentMp = 40,
        MaxCp = 60,
        CurrentCp = 60,
        Karma = 0,
        PkKills = 0,
        PvpKills = 0,
        ClanId = 0,
        X = 82512,
        Y = 148649,
        Z = -3495,
        AccessLevel = accessLevel,
        DeleteTime = deleteTime,
        LastAccess = lastAccess,
        Title = string.Empty,
        WeaponEnchant = 0,
        Paperdoll = paperdoll ?? new Dictionary<int, int>(),
    };

    /// <summary>The row a store holds after an insert of <paramref name="character"/>, as the selection reads it back.</summary>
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
