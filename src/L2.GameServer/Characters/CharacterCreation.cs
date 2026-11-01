#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/network/clientpackets/CharacterCreate.java (runImpl and initNewChar) and entity/actor/Player.java (create and createDb) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Ids;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.Sandbox;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Characters;

/// <summary>The reasons a character is not created. The values are the reference's codes, which the <c>CharCreateFail</c> packet carries.</summary>
public enum CharacterCreationRefusal
{
    CreationFailed = 0x00,
    TooManyCharacters = 0x01,
    NameAlreadyExists = 0x02,
    NameTooLong = 0x03,
    IncorrectName = 0x04,
}

/// <summary>
/// The fields of the client's creation packet. The hair style, the hair colour and the face are the reference's signed bytes, so a value that
/// wraps in the byte arrives here as the wrapped value.
/// </summary>
public sealed record CharacterCreationRequest(string Name, bool IsFemale, int ClassId, int HairStyle, int HairColor, int Face);

/// <summary>
/// Creates a character. The checks run in the reference's order, and the first that fails gives the refusal. The count of the account and the name
/// are checked under one lock with the insert, as the reference holds its lock until the row is written, so two creations cannot take one name.
/// </summary>
public sealed class CharacterCreation
{
    /// <summary>The level a new character starts at. The reference's <c>StartingLevel</c> is 1 in the shipped configuration.</summary>
    private const int StartingLevel = 1;

    private const int MaxFace = 2;
    private const int MaxMaleHairStyle = 4;
    private const int MaxFemaleHairStyle = 6;
    private const int MaxHairColor = 3;

    private readonly ICharacterStore _store;
    private readonly int _maxCharactersPerAccount;
    private readonly CharacterCreationConfig _config;
    private readonly GameData _data;
    private readonly SandboxConfig _sandbox;
    private readonly TimeProvider _time;
    private readonly Func<IdAllocator?> _objectIds;
    private readonly ILogger<CharacterCreation> _logger;
    private readonly CharacterNameRules _names;
    private readonly object _gate = new();

    public CharacterCreation(
        ICharacterStore store,
        int maxCharactersPerAccount,
        CharacterCreationConfig config,
        GameData data,
        SandboxConfig sandbox,
        TimeProvider time,
        Func<IdAllocator?> objectIds,
        ILogger<CharacterCreation> logger)
    {
        _store = store;
        _maxCharactersPerAccount = maxCharactersPerAccount;
        _config = config;
        _data = data;
        _sandbox = sandbox;
        _time = time;
        _objectIds = objectIds;
        _logger = logger;
        _names = new CharacterNameRules(config);
        if (_names.UsesFallbackPattern)
        {
            _logger.LogWarning("CnameTemplate '{Template}' is not a valid pattern; every name that has letters or digits is accepted.", config.NameTemplate);
        }
    }

    /// <summary>
    /// Creates the character of <paramref name="request"/> for <paramref name="account"/>. Returns the refusal the client is shown, or null when the
    /// character was written. The character starts at the sandbox point, with full HP and MP and the starting vitality, as the reference's
    /// <c>initNewChar</c> sets it; the starting items, shortcuts and skills come with the milestones that add them.
    /// </summary>
    /// <param name="forAgent">
    /// Whether the character is made for a bridge agent. An agent is made of any class of the datapack, a second profession included, and is not counted
    /// against the characters an account may have, as the reference's agents are made directly. The name, the face and the race are checked all the same.
    /// </param>
    public CharacterCreationRefusal? Create(string account, CharacterCreationRequest request, bool forAgent = false)
    {
        var refusal = _names.Check(request.Name);
        if (refusal is not null)
        {
            return refusal;
        }

        if (request.Face is < 0 or > MaxFace)
        {
            return CharacterCreationRefusal.CreationFailed;
        }

        var maxHairStyle = request.IsFemale ? MaxFemaleHairStyle : MaxMaleHairStyle;
        if (request.HairStyle is < 0 || request.HairStyle > maxHairStyle)
        {
            return CharacterCreationRefusal.CreationFailed;
        }

        if (request.HairColor is < 0 or > MaxHairColor)
        {
            return CharacterCreationRefusal.CreationFailed;
        }

        lock (_gate)
        {
            try
            {
                return CheckAndInsert(account, request, forAgent);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // A failed read is refused the same way as a failed insert: the client is answered, and the reason is in the log.
                _logger.LogError(exception, "The creation of {Name} for account {Account} could not be checked; it is refused.", request.Name, account);
                return CharacterCreationRefusal.CreationFailed;
            }
        }
    }

    /// <summary>The checks that need the store, in the reference's order, and then the insert. Runs under the lock of <see cref="Create"/>.</summary>
    private CharacterCreationRefusal? CheckAndInsert(string account, CharacterCreationRequest request, bool forAgent)
    {
        if (!forAgent && _maxCharactersPerAccount != 0 && _store.ListByAccount(account).Count >= _maxCharactersPerAccount)
        {
            return CharacterCreationRefusal.TooManyCharacters;
        }

        if (_store.NameExists(request.Name))
        {
            return CharacterCreationRefusal.NameAlreadyExists;
        }

        var info = PlayerClasses.Find(request.ClassId);
        var template = _data.Templates.Find(request.ClassId);
        if (info is null || template is null || (info.ParentId is not null && !forAgent))
        {
            return CharacterCreationRefusal.CreationFailed;
        }

        if (!_config.AllowedRaces.Contains(info.Race))
        {
            return CharacterCreationRefusal.CreationFailed;
        }

        var character = NewCharacterFor(account, request, info, template);
        return Insert(character) ? null : CharacterCreationRefusal.CreationFailed;
    }

    /// <summary>
    /// The row of a level-one character, without its object id, which <see cref="Insert"/> takes. The maximum HP, MP and CP are the level-up gain of
    /// the class multiplied by the bonus of the attribute that scales it: HP and CP scale with CON and MP with MEN, as the reference's
    /// <c>FuncMaxHpMul</c>, <c>FuncMaxCpMul</c> and <c>FuncMaxMpMul</c> do.
    /// </summary>
    private NewCharacter NewCharacterFor(string account, CharacterCreationRequest request, PlayerClassInfo info, PlayerTemplate template)
    {
        var gain = _data.LevelUps.Get(request.ClassId, StartingLevel);
        var constitution = _data.StatBonus.Get(BaseStat.Constitution, template.Constitution);
        var mentality = _data.StatBonus.Get(BaseStat.Mentality, template.Mentality);
        return new NewCharacter(
            ObjectId: 0,
            AccountName: account,
            Name: request.Name,
            Race: info.Race,
            ClassId: request.ClassId,
            Sex: request.IsFemale ? 1 : 0,
            Face: request.Face,
            HairStyle: request.HairStyle,
            HairColor: request.HairColor,
            Level: StartingLevel,
            MaxHp: (int)(gain.Hp * constitution),
            MaxMp: (int)(gain.Mp * mentality),
            MaxCp: (int)(gain.Cp * constitution),
            X: _sandbox.StartPoint.X,
            Y: _sandbox.StartPoint.Y,
            Z: _sandbox.StartPoint.Z,
            VitalityPoints: _config.StartingVitalityPoints,
            Title: _config.StartingTitle,
            CreateDate: _time.GetLocalNow().DateTime.Date,
            LastAccess: _time.GetUtcNow().ToUnixTimeMilliseconds(),
            Items: StarterItems(request.ClassId));
    }

    /// <summary>
    /// The starting items of a class, as the reference's <c>initNewChar</c> gives them. An item that can be worn and is marked as worn goes to the first
    /// paperdoll slot its body part takes that is still free. An item that cannot be worn in a free slot stays in the inventory. An item whose template
    /// is not in the datapack is logged and not given, as the reference does. The object ids are taken when the row is written.
    /// </summary>
    private List<NewItem> StarterItems(int classId)
    {
        var items = new List<NewItem>();
        var worn = new HashSet<int>();
        var inventorySlot = 0;
        foreach (var starter in _data.InitialEquipment.For(classId))
        {
            var template = _data.Items.Find(starter.ItemId);
            if (template is null)
            {
                _logger.LogWarning("The starting item {ItemId} of class {ClassId} is not in the datapack; it is not given.", starter.ItemId, classId);
                continue;
            }

            var paperdollSlot = starter.Equipped && template.IsEquipable ? FreePaperdollSlot(template.BodyPart, worn) : null;
            items.Add(paperdollSlot is { } slot
                ? new NewItem(0, starter.ItemId, starter.Count, ItemLocation.Paperdoll, slot)
                : new NewItem(0, starter.ItemId, starter.Count, ItemLocation.Inventory, inventorySlot++));
        }

        return items;
    }

    /// <summary>The first slot the body part can take that is not yet in <paramref name="worn"/>. The slot is then taken, so the next item cannot take it.</summary>
    private static int? FreePaperdollSlot(BodyPart bodyPart, HashSet<int> worn)
    {
        foreach (var candidate in bodyPart.PaperdollSlots())
        {
            if (worn.Add(candidate))
            {
                return candidate;
            }
        }

        return null;
    }

    /// <summary>
    /// Takes an object id for the character and one for each of its items, and writes the row with them. A failure gives every id back and is logged,
    /// and the creation is refused.
    /// </summary>
    private bool Insert(NewCharacter character)
    {
        var taken = new List<int>();
        try
        {
            var allocator = _objectIds() ?? throw new InvalidOperationException("The object id allocator is not ready.");
            var objectId = Take(allocator, taken);
            var items = character.Items.Select(item => item with { ObjectId = Take(allocator, taken) }).ToList();
            _store.Create(character with { ObjectId = objectId, Items = items });
            _logger.LogInformation("Created character {Name} ({ObjectId}) for account {Account}.", character.Name, objectId, character.AccountName);
            return true;
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            var allocator = _objectIds();
            foreach (var id in taken)
            {
                allocator?.ReleaseId(id);
            }

            _logger.LogError(exception, "The character {Name} of account {Account} could not be written; the creation is refused.", character.Name, character.AccountName);
            return false;
        }
    }

    private static int Take(IdAllocator allocator, List<int> taken)
    {
        var id = allocator.GetNextId();
        taken.Add(id);
        return id;
    }
}
