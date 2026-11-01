#nullable enable
namespace L2.GameServer.Characters;

/// <summary>
/// The part of a character that changes while it plays and is written when it leaves the world: the place, the current HP, MP and CP, the level, the
/// experience and the access level. The administrative commands change the last four; the items are written by <see cref="ICharacterStore.SaveItems"/>.
/// </summary>
public sealed record CharacterState(
    int ObjectId,
    int X,
    int Y,
    int Z,
    double CurrentHp,
    double CurrentMp,
    double CurrentCp,
    int Level = 1,
    long Exp = 0,
    long Sp = 0,
    int AccessLevel = 0);
