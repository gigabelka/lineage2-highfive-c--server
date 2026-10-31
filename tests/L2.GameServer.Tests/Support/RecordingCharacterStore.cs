using L2.GameServer.Characters;

namespace L2.GameServer.Tests.Support;

/// <summary>An in-memory character table that records the removals and the deletion times it is asked for.</summary>
internal sealed class RecordingCharacterStore(params CharacterRecord[] characters) : ICharacterStore
{
    private readonly List<CharacterRecord> _rows = [.. characters];

    public List<int> Deleted { get; } = [];

    public Dictionary<int, long> DeleteTimes { get; } = [];

    public IReadOnlyList<CharacterRecord> ListByAccount(string accountName) =>
        _rows.Where(row => row.AccountName == accountName).ToList();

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
        int accessLevel = 0) => new()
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
        Paperdoll = new Dictionary<int, int>(),
    };
}
