#nullable enable
using L2.GameServer.Data;

namespace L2.GameServer.Characters;

/// <summary>
/// A character row about to be inserted. The store writes the counters the reference's insert leaves at zero (experience, skill points, karma, kills,
/// clan) and the columns it leaves at the table's defaults. A new character has full HP and MP and no CP.
/// </summary>
public sealed record NewCharacter(
    int ObjectId,
    string AccountName,
    string Name,
    Race Race,
    int ClassId,
    int Sex,
    int Face,
    int HairStyle,
    int HairColor,
    int Level,
    int MaxHp,
    int MaxMp,
    int MaxCp,
    int X,
    int Y,
    int Z,
    int VitalityPoints,
    string Title,
    DateTime CreateDate,
    long LastAccess);
