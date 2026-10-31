#nullable enable
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Items;
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// A character in the world. It is built from the row the character was selected with, the template of its class and the items it owns. The stats
/// and the skills come with M5 and M6; until then the attributes, the speeds and the collision are the template's. A character starts walking, as the
/// reference's does: its run flag is false until the client asks for a run.
/// </summary>
public sealed class Player : Playable
{
    public Player(WorldRegistry registry, CharacterRecord record, PlayerTemplate template, PlayerInventory inventory)
        : base(registry, record.ObjectId, record.Name)
    {
        CharacterId = record.ObjectId;
        AccountName = record.AccountName;
        Race = record.Race;
        IsFemale = record.Sex == 1;
        ClassId = record.ClassId;
        BaseClassId = record.BaseClassId;
        Face = record.Face;
        HairStyle = record.HairStyle;
        HairColor = record.HairColor;
        Title = record.Title;
        Level = record.Level;
        Exp = record.Exp;
        Sp = record.Sp;
        VitalityPoints = record.VitalityPoints;
        Karma = record.Karma;
        PkKills = record.PkKills;
        PvpKills = record.PvpKills;
        ClanId = record.ClanId;
        AccessLevel = record.AccessLevel;
        Template = template;
        Inventory = inventory;

        SetPosition(record.X, record.Y, record.Z);
        ClientZ = record.Z;
        var collision = IsFemale ? template.CollisionFemale : template.CollisionMale;
        CollisionRadius = collision.Radius;
        CollisionHeight = collision.Height;
        WalkSpeed = template.Walk;
        RunSpeed = template.Run;
        SwimWalkSpeed = template.SwimWalk;
        SwimRunSpeed = template.SwimRun;
        MoveSpeed = WalkSpeed;

        MaxHp = record.MaxHp;
        CurrentHp = record.CurrentHp;
        MaxMp = record.MaxMp;
        CurrentMp = record.CurrentMp;
        MaxCp = record.MaxCp;
        CurrentCp = record.CurrentCp;
    }

    /// <summary>The primary key of the character in the <c>characters</c> table. It is the same number as <see cref="WorldObject.ObjectId"/>.</summary>
    public int CharacterId { get; }

    public string AccountName { get; }

    public Race Race { get; }

    public bool IsFemale { get; }

    /// <summary>The class the character plays now. A character that has changed class keeps its base class in <see cref="BaseClassId"/>.</summary>
    public int ClassId { get; }

    public int BaseClassId { get; }

    public int Face { get; }

    public int HairStyle { get; }

    public int HairColor { get; }

    public string Title { get; }

    public int Level { get; set; }

    public long Exp { get; set; }

    public long Sp { get; set; }

    public int VitalityPoints { get; }

    public int Karma { get; }

    public int PkKills { get; }

    public int PvpKills { get; }

    public int ClanId { get; }

    /// <summary>A negative access level marks a banned character. The enter-world packet is refused for it.</summary>
    public int AccessLevel { get; }

    /// <summary>The template of the class, which gives the base attributes and the speeds of the character.</summary>
    public PlayerTemplate Template { get; }

    /// <summary>The items the character owns.</summary>
    public PlayerInventory Inventory { get; }

    /// <summary>Units per second when the character walks, from the template.</summary>
    public double WalkSpeed { get; }

    /// <summary>Units per second when the character runs, from the template.</summary>
    public double RunSpeed { get; }

    /// <summary>Units per second when the character swims and walks, from the template.</summary>
    public double SwimWalkSpeed { get; }

    /// <summary>Units per second when the character swims and runs, from the template.</summary>
    public double SwimRunSpeed { get; }

    /// <summary>The height of the body, in units. The radius is <see cref="Creature.CollisionRadius"/>.</summary>
    public double CollisionHeight { get; }

    /// <summary>Whether the character runs rather than walks. It starts walking, and the client's run toggle sets it.</summary>
    public bool IsRunning { get; set; }

    /// <summary>The height the client reported last time it validated its position. The server follows a height step against it.</summary>
    public int ClientZ { get; set; }
}
