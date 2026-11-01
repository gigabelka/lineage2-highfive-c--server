#nullable enable
using L2.GameServer.AI;
using L2.GameServer.Characters;
using L2.GameServer.Data;
using L2.GameServer.Groups;
using L2.GameServer.Items;
using L2.GameServer.Skills;
using L2.GameServer.Stats;
using L2.GameServer.World;

namespace L2.GameServer.Actors;

/// <summary>
/// A character in the world. It is built from the row the character was selected with, the template of its class, the level-up table and the items it
/// owns. Its statistics come from the class base and its calculators, which the character's curves join at the start; its skills come with M6. A
/// character starts walking, as the reference's does: its run flag is false until the client asks for a run.
/// </summary>
public sealed partial class Player : Playable
{
    public Player(WorldRegistry registry, CharacterRecord record, PlayerTemplate template, PlayerLevelUps levelUps, PlayerInventory inventory)
        : base(registry, record.ObjectId, record.Name, new PlayerBaseStats(template, levelUps), record.Level)
    {
        Ai = new PlayerAi(this);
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
        Exp = record.Exp;
        Sp = record.Sp;
        VitalityPoints = record.VitalityPoints;
        Karma = record.Karma;
        PkKills = record.PkKills;
        PvpKills = record.PvpKills;
        ClanId = record.ClanId;
        AccessLevel = record.AccessLevel;
        IsNoble = record.IsNoble;
        Template = template;
        Inventory = inventory;

        SetPosition(record.X, record.Y, record.Z);
        ClientZ = record.Z;
        var collision = IsFemale ? template.CollisionFemale : template.CollisionMale;
        CollisionRadius = collision.Radius;
        CollisionHeight = collision.Height;

        CurrentHp = record.CurrentHp;
        CurrentMp = record.CurrentMp;
        CurrentCp = record.CurrentCp;

        foreach (var curve in BaseCurves.ForCharacter)
        {
            Stats.AddFunc(curve);
        }

        InitialiseEquipment();
    }

    /// <summary>The primary key of the character in the <c>characters</c> table. It is the same number as <see cref="WorldObject.ObjectId"/>.</summary>
    public int CharacterId { get; }

    public string AccountName { get; }

    public Race Race { get; }

    public bool IsFemale { get; }

    /// <summary>The class the character plays now. A character that has changed class keeps its base class in <see cref="BaseClassId"/>.</summary>
    public int ClassId { get; private set; }

    public int BaseClassId { get; private set; }

    /// <summary>
    /// Whether the character is noble. A class change option of <c>ClassMaster.xml</c>, or the voiced <c>.noblesse</c> command, sets it, and it is written with
    /// the character.
    /// </summary>
    public bool IsNoble { get; set; }

    public int Face { get; }

    public int HairStyle { get; }

    public int HairColor { get; }

    /// <summary>The title the client shows over the name. An administrator may change it with <c>//settitle</c>.</summary>
    public string Title { get; set; }

    public long Exp { get; set; }

    public long Sp { get; set; }

    public int VitalityPoints { get; }

    /// <summary>The karma of the character. An administrative command changes it, and <c>SaveState</c> writes it.</summary>
    public int Karma { get; set; }

    /// <summary>The number of characters the character has killed.</summary>
    public int PkKills { get; set; }

    /// <summary>The number of characters the character has defeated.</summary>
    public int PvpKills { get; set; }

    public int ClanId { get; }

    /// <summary>The party this character is in, or null. The party sets it when the character joins or leaves.</summary>
    public Party? Party { get; internal set; }

    /// <summary>True while the character is in a party.</summary>
    public bool IsInParty => Party is not null;

    /// <summary>The summon that is out: a servitor, and a pet once the pets are ported. A character has at most one, and it is null while none is out.</summary>
    public Summon? Summon { get; internal set; }

    /// <summary>
    /// The skill the character asked for while another cast was under way. It starts when that cast lands, and each new request replaces it; the next
    /// cast that starts clears it, and an aborted cast does not start it, as the reference's queued skill works.
    /// </summary>
    public Skill? QueuedSkill { get; internal set; }

    /// <summary>
    /// The intelligence that drives the character when no client does. A character that a client drives never thinks: the client sends its actions.
    /// </summary>
    public PlayerAi Ai { get; }

    /// <summary>
    /// The client of the character, or null for a character that no client drives: the bridge's agents are such characters. The administrative commands and
    /// the notices that change what the client shows are sent through it.
    /// </summary>
    public IPlayerNotifier? Notifier { get; set; }

    /// <summary>
    /// Raises the character to a level and sets its experience to the amount of the level, as the bridge's agents are raised. A level is never lowered:
    /// the caller checks it. The vitals are not touched, so the caller sets them to the new maxima.
    /// </summary>
    public void RaiseTo(int level, long exp)
    {
        Level = level;
        Exp = exp;
    }

    /// <summary>Sets the current HP, MP and CP to their maxima. A dead character stays dead; the caller revives it when that is wanted.</summary>
    public void RefillVitals()
    {
        CurrentHp = MaxHp;
        CurrentMp = MaxMp;
        CurrentCp = MaxCp;
    }

    /// <summary>
    /// Moves the character to a point at once, as an administrative teleport does: the attack and the cast are broken, the walk stops, and the client is told
    /// where the server put the character. The instance changes only when <paramref name="instanceId"/> names another one.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException">The point is outside the map, or the instance does not exist.</exception>
    public void TeleportTo(int x, int y, int z, int? instanceId = null, int? heading = null)
    {
        BreakAttack();
        AbortCast();
        StopMove();
        if (!Registry.Teleport(this, x, y, z, instanceId ?? InstanceId))
        {
            throw new ArgumentOutOfRangeException(nameof(instanceId), instanceId, "The instance does not exist.");
        }

        if (heading is { } value)
        {
            SetHeading(value);
        }

        Notifier?.SendTeleport(X, Y, Z, Heading);
    }

    /// <summary>
    /// Accepts the resurrection that another character offered this one, when there is one. The vitals are restored by the percent the offer carries. Returns
    /// whether an offer was accepted; a character that is alive, or has no offer, is left as it is.
    /// </summary>
    public bool AcceptRevive()
    {
        var request = PendingRevive;
        if (request is null || !IsDead)
        {
            return false;
        }

        PendingRevive = null;
        var share = request.RestorePercent / 100.0;
        return Revive(share, share, share);
    }

    /// <summary>Whether the cloak slot is enabled, which an Enable Cloak effect sets while it lasts. The reference's cloak status is read by the conditions and the packets.</summary>
    public bool CloakSlotEnabled { get; set; }

    /// <summary>Whether the class of the character is a mage class. The reference reads it from its class table.</summary>
    public bool IsMageClass => PlayerClasses.Get(ClassId).IsMage;

    /// <summary>The resurrection another character offered this one and that waits for its answer, or null when none is offered.</summary>
    public ReviveRequest? PendingRevive { get; private set; }

    /// <summary>Whether a resurrection is offered to the character and has not been answered.</summary>
    public bool IsReviveRequested => PendingRevive is not null;

    /// <summary>
    /// Offers a resurrection to this dead character from another character, as the reference's <c>reviveRequest</c> does. Nothing is offered when the
    /// character is alive, cannot be resurrected, or already has an offer waiting. The percent of the restore is the skill's power, read through the wit of
    /// the reviver. The character's answer is a packet, which is not ported; until it is, the offer stays pending.
    /// </summary>
    /// <returns>Whether the offer was made.</returns>
    public bool RequestRevive(Creature reviver, double power)
    {
        if (!IsDead || IsResurrectionBlocked || IsReviveRequested)
        {
            return false;
        }

        PendingRevive = new ReviveRequest(reviver, Formulas.CalculateSkillResurrectRestorePercent(power, reviver));
        return true;
    }

    /// <summary>A negative access level marks a banned character. The enter-world packet is refused for it. An administrator may lower it with <c>//gm</c>.</summary>
    public int AccessLevel { get; set; }

    /// <summary>
    /// Whether an administrator made the character invulnerable with <c>//invul</c>. The flag is on top of the invulnerability the effects give, and lives
    /// until the character leaves the world or the administrator clears it.
    /// </summary>
    public bool IsInvulnerable { get; set; }

    /// <summary>Whether a skill or an administrator made the character invulnerable. Damage that reaches it is dropped.</summary>
    public override bool IsInvul => IsInvulnerable || base.IsInvul;

    /// <summary>The template of the class, which gives the base attributes and the speeds of the character.</summary>
    public PlayerTemplate Template { get; private set; }

    /// <summary>
    /// Moves the character to another class of its race. The class becomes both its class and its base class, as the reference's class change does when no
    /// subclass is active, and the base values of the new class replace the old ones. The skills of the new class are learned by the caller, which has the class
    /// trees and the skill table; the current vitals are clamped to the new maxima.
    /// </summary>
    public void ChangeClass(int classId, PlayerTemplate template, PlayerLevelUps levelUps)
    {
        ClassId = classId;
        BaseClassId = classId;
        Template = template;
        Base = new PlayerBaseStats(template, levelUps);
        CurrentHp = Math.Min(CurrentHp, MaxHp);
        CurrentMp = Math.Min(CurrentMp, MaxMp);
        CurrentCp = Math.Min(CurrentCp, MaxCp);
    }

    /// <summary>The items the character owns.</summary>
    public PlayerInventory Inventory { get; }

    /// <summary>The height of the body, in units. The radius is <see cref="Creature.CollisionRadius"/>.</summary>
    public double CollisionHeight { get; }

    /// <summary>The height the client reported last time it validated its position. The server follows a height step against it.</summary>
    public int ClientZ { get; set; }

    /// <summary>The character's class is its class balance: the multipliers of the formulas are read by the class id.</summary>
    public override int? BalanceClassId => ClassId;

    /// <summary>A weapon is in the right hand when the character wears one. The formulas read that.</summary>
    public override bool HasActiveWeapon => Inventory.Weapon is not null;
}
