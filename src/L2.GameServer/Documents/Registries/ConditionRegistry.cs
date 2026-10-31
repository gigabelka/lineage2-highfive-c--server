#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/DocumentBase.java (the case labels of parsePlayerCondition, parseTargetCondition, parseUsingCondition and parseGameCondition, each of which builds one condition class) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
namespace L2.GameServer.Documents.Registries;

/// <summary>
/// A name of an attribute condition. <see cref="Implemented"/> is false for a stub: the name resolves and the datapack's check is read, but the condition
/// throws <see cref="NotSupportedException"/> when it is evaluated, until its handler lands.
/// </summary>
public sealed record ConditionEntry(ConditionScope Scope, string Name, bool Implemented);

/// <summary>
/// The attribute conditions by their element and name. The reference matches the names without regard to case, and an attribute it does not list is
/// dropped without a message, so the registry test reports every name the datapack uses that is not here.
/// </summary>
public static class ConditionRegistry
{
    /// <summary>The 91 names of the reference's condition switches, in the lower case the reference compares them with.</summary>
    private static readonly (ConditionScope Scope, string Name)[] Names =
    [
        (ConditionScope.Player, "races"),
        (ConditionScope.Player, "level"),
        (ConditionScope.Player, "levelrange"),
        (ConditionScope.Player, "resting"),
        (ConditionScope.Player, "flying"),
        (ConditionScope.Player, "moving"),
        (ConditionScope.Player, "running"),
        (ConditionScope.Player, "standing"),
        (ConditionScope.Player, "behind"),
        (ConditionScope.Player, "front"),
        (ConditionScope.Player, "chaotic"),
        (ConditionScope.Player, "olympiad"),
        (ConditionScope.Player, "ishero"),
        (ConditionScope.Player, "ispvpflagged"),
        (ConditionScope.Player, "transformationid"),
        (ConditionScope.Player, "isridingstrider"),
        (ConditionScope.Player, "hp"),
        (ConditionScope.Player, "mp"),
        (ConditionScope.Player, "cp"),
        (ConditionScope.Player, "grade"),
        (ConditionScope.Player, "pkcount"),
        (ConditionScope.Player, "siegezone"),
        (ConditionScope.Player, "siegeside"),
        (ConditionScope.Player, "charges"),
        (ConditionScope.Player, "souls"),
        (ConditionScope.Player, "weight"),
        (ConditionScope.Player, "invsize"),
        (ConditionScope.Player, "isclanleader"),
        (ConditionScope.Player, "pledgeclass"),
        (ConditionScope.Player, "clanhall"),
        (ConditionScope.Player, "fort"),
        (ConditionScope.Player, "castle"),
        (ConditionScope.Player, "sex"),
        (ConditionScope.Player, "flymounted"),
        (ConditionScope.Player, "vehiclemounted"),
        (ConditionScope.Player, "landingzone"),
        (ConditionScope.Player, "active_effect_id"),
        (ConditionScope.Player, "active_effect_id_lvl"),
        (ConditionScope.Player, "active_skill_id"),
        (ConditionScope.Player, "active_skill_id_lvl"),
        (ConditionScope.Player, "class_id_restriction"),
        (ConditionScope.Player, "subclass"),
        (ConditionScope.Player, "instanceid"),
        (ConditionScope.Player, "agathionid"),
        (ConditionScope.Player, "cloakstatus"),
        (ConditionScope.Player, "haspet"),
        (ConditionScope.Player, "servitornpcid"),
        (ConditionScope.Player, "npcidradius"),
        (ConditionScope.Player, "callpc"),
        (ConditionScope.Player, "cancreatebase"),
        (ConditionScope.Player, "cancreateoutpost"),
        (ConditionScope.Player, "canescape"),
        (ConditionScope.Player, "canrefuelairship"),
        (ConditionScope.Player, "canresurrect"),
        (ConditionScope.Player, "cansummon"),
        (ConditionScope.Player, "cansummonsiegegolem"),
        (ConditionScope.Player, "cansweep"),
        (ConditionScope.Player, "cantakecastle"),
        (ConditionScope.Player, "cantakefort"),
        (ConditionScope.Player, "cantransform"),
        (ConditionScope.Player, "canuntransform"),
        (ConditionScope.Player, "insidezoneid"),
        (ConditionScope.Player, "checkabnormal"),
        (ConditionScope.Player, "categorytype"),
        (ConditionScope.Target, "aggro"),
        (ConditionScope.Target, "siegezone"),
        (ConditionScope.Target, "level"),
        (ConditionScope.Target, "levelrange"),
        (ConditionScope.Target, "mypartyexceptme"),
        (ConditionScope.Target, "playable"),
        (ConditionScope.Target, "class_id_restriction"),
        (ConditionScope.Target, "active_effect_id"),
        (ConditionScope.Target, "active_effect_id_lvl"),
        (ConditionScope.Target, "active_skill_id"),
        (ConditionScope.Target, "active_skill_id_lvl"),
        (ConditionScope.Target, "abnormal"),
        (ConditionScope.Target, "mindistance"),
        (ConditionScope.Target, "race"),
        (ConditionScope.Target, "using"),
        (ConditionScope.Target, "npcid"),
        (ConditionScope.Target, "npctype"),
        (ConditionScope.Target, "weight"),
        (ConditionScope.Target, "invsize"),
        (ConditionScope.Using, "kind"),
        (ConditionScope.Using, "slot"),
        (ConditionScope.Using, "skill"),
        (ConditionScope.Using, "slotitem"),
        (ConditionScope.Using, "weaponchange"),
        (ConditionScope.Game, "skill"),
        (ConditionScope.Game, "night"),
        (ConditionScope.Game, "chance"),
    ];

    private static readonly Dictionary<ConditionScope, Dictionary<string, ConditionEntry>> Entries = Build();

    /// <summary>The number of condition names the registry holds, over all scopes.</summary>
    public static int Count => Entries.Values.Sum(names => names.Count);

    /// <summary>The entry for a name in an element, matched without regard to case, or null when the reference has no check under that name there.</summary>
    public static ConditionEntry? Find(ConditionScope scope, string name) =>
        Entries.TryGetValue(scope, out var names) && names.TryGetValue(name, out var entry) ? entry : null;

    private static Dictionary<ConditionScope, Dictionary<string, ConditionEntry>> Build()
    {
        var entries = new Dictionary<ConditionScope, Dictionary<string, ConditionEntry>>();
        foreach (var (scope, name) in Names)
        {
            if (!entries.TryGetValue(scope, out var names))
            {
                names = new Dictionary<string, ConditionEntry>(StringComparer.OrdinalIgnoreCase);
                entries.Add(scope, names);
            }

            names.Add(name, new ConditionEntry(scope, name, Implemented: false));
        }

        return entries;
    }
}
