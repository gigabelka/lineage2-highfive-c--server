using L2.GameServer.Characters;
using L2.GameServer.Data;

namespace L2.Integration.Tests.GameServer.Support;

/// <summary>
/// An in-memory character table. It records what the game asks it to remove and the deletion times it sets, so a test can check the effect of a
/// packet. The rows are read from a worker thread, so every access takes the lock.
/// </summary>
internal sealed class FakeCharacterStore(params CharacterRecord[] characters) : ICharacterStore
{
    private readonly object _lock = new();
    private readonly List<CharacterRecord> _rows = [.. characters];
    private readonly List<int> _deleted = [];
    private readonly Dictionary<int, long> _deleteTimes = [];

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
            _rows.RemoveAll(row => row.ObjectId == objectId);
        }
    }
}

/// <summary>A character table whose every read fails, as a database that went away does.</summary>
internal sealed class FailingCharacterStore : ICharacterStore
{
    public IReadOnlyList<CharacterRecord> ListByAccount(string accountName) =>
        throw new InvalidOperationException("The database is not reachable.");

    public void SetDeleteTime(int objectId, long deleteTime) =>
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
}
