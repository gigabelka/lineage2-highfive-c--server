#nullable enable
using L2.GameServer.Data;
using L2.GameServer.Items;

namespace L2.GameServer.Characters;

/// <summary>
/// A character row about to be inserted, with the items it starts with. The store writes the counters the reference's insert leaves at zero
/// (experience, skill points, karma, kills, clan) and the columns it leaves at the table's defaults. A new character has full HP and MP and no CP. The items
/// are written in the same transaction as the row, and their object ids are already taken.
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
    long LastAccess,
    IReadOnlyList<NewItem> Items);
