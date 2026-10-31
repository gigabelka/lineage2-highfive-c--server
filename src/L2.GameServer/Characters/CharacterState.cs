#nullable enable
namespace L2.GameServer.Characters;

/// <summary>
/// The part of a character that changes while it plays and is written when it leaves the world: the place, and the current HP, MP and CP. The other
/// columns (experience, level, items) are written by the milestones that change them.
/// </summary>
public sealed record CharacterState(int ObjectId, int X, int Y, int Z, double CurrentHp, double CurrentMp, double CurrentCp);
