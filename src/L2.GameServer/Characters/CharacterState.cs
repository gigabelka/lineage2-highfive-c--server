#nullable enable
namespace L2.GameServer.Characters;

/// <summary>
/// The part of a character that changes while it plays and is written when it leaves the world: the place, the current and the maximum HP, MP and CP, the
/// level, the experience, the access level, the karma, the two kill counts, the title, the class and the noble flag. The administrative and the voiced
/// commands change these; the items are written by <see cref="ICharacterStore.SaveItems"/>. The maxima are computed from the statistics, and the reference
/// writes them with the current values so that the selection list and an outside reader see the character's real maxima after a level change.
/// </summary>
public sealed record CharacterState(
    int ObjectId,
    int X,
    int Y,
    int Z,
    double CurrentHp,
    double CurrentMp,
    double CurrentCp,
    int MaxHp = 0,
    int MaxMp = 0,
    int MaxCp = 0,
    int Level = 1,
    long Exp = 0,
    long Sp = 0,
    int AccessLevel = 0,
    int Karma = 0,
    int PkKills = 0,
    int PvpKills = 0,
    string Title = "",
    int ClassId = 0,
    int BaseClassId = 0,
    bool IsNoble = false);
