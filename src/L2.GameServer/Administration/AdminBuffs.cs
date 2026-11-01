#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminBuffs.java (the buff of a skill, the two lists of the effects of a
// creature, the removal of one effect or all of them, the area cancel and the removal of the reuse delays) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Text;
using L2.GameServer.Actors;
using L2.GameServer.Effects;
using L2.GameServer.Handlers;
using L2.GameServer.Skills;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// The effects of a creature as an administrator sees them: <c>//buff</c> gives a skill's effects, <c>//getbuffs</c> and <c>//getbuffs_ps</c> list the active
/// and the passive ones, <c>//stopbuff</c> and <c>//stopallbuffs</c> end them, <c>//areacancel</c> ends every effect around the administrator, and
/// <c>//removereuse</c> clears the reuse delays of a character.
/// </summary>
/// <remarks>
/// The reference lists an effect with its icon, its time left and a link; the port lists the skill, the level and the id, because its pages are generated from
/// the same HTML file without the client's buff window. The page keeps the reference's two placeholders, %buffsText% and %passives%, so the button that switches
/// between the active and the passive list works.
/// </remarks>
public sealed class AdminBuffs(WorldRegistry world, SkillTable skills, AdminHtml html) : IAdminCommandHandler
{
    /// <summary>The number of effects one page lists.</summary>
    private const int PageSize = 10;

    private static readonly string[] CommandNames =
    [
        "admin_buff",
        "admin_getbuffs",
        "admin_getbuffs_ps",
        "admin_stopbuff",
        "admin_stopallbuffs",
        "admin_areacancel",
        "admin_removereuse",
    ];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        return token.ToLowerInvariant() switch
        {
            "admin_buff" => Buff(player, arguments),
            "admin_getbuffs" => ShowBuffs(player, arguments, passive: false),
            "admin_getbuffs_ps" => ShowBuffs(player, arguments, passive: true),
            "admin_stopbuff" => StopBuff(player, arguments),
            "admin_stopallbuffs" => StopAllBuffs(player, arguments),
            "admin_areacancel" => CancelAround(player, arguments),
            "admin_removereuse" => RemoveReuse(player, arguments),
            _ => false,
        };
    }

    /// <summary>Applies a skill to the administrator's target, with the level the command names or the first one.</summary>
    private bool Buff(Player admin, string[] arguments)
    {
        if (admin.Target is not Creature target)
        {
            AdminCommands.Message(admin, "You must target a creature.");
            return false;
        }

        if (arguments.Length == 0 || !int.TryParse(arguments[0], out var skillId))
        {
            AdminCommands.Message(admin, "Usage: //buff <skill id> [level]");
            return false;
        }

        var level = 1;
        if (arguments.Length > 1 && !int.TryParse(arguments[1], out level))
        {
            AdminCommands.Message(admin, "Specify a valid skill level.");
            return false;
        }

        if (skills.Find(skillId, level) is not { } skill)
        {
            AdminCommands.Message(admin, $"The skill {skillId} has no level {level}.");
            return false;
        }

        skill.EnsureEffects();
        skill.ApplyEffects(admin, target, instant: true, abnormalTime: 0);
        AdminCommands.Message(admin, $"Applied {skill.Name} ({skillId}, {level}) to {target.Name}.");
        return true;
    }

    /// <summary>Lists the active effects of a character, or its passives, a page at a time.</summary>
    private bool ShowBuffs(Player admin, string[] arguments, bool passive)
    {
        Creature? target = null;
        var page = 0;
        if (arguments.Length > 0 && world.FindPlayer(arguments[0]) is { } named)
        {
            target = named;
            if (arguments.Length > 1 && int.TryParse(arguments[1], out var requested))
            {
                page = requested;
            }
        }
        else if (arguments.Length > 0 && int.TryParse(arguments[0], out var requested))
        {
            target = admin.Target as Creature;
            page = requested;
        }
        else
        {
            target = admin.Target as Creature;
        }

        if (target is null)
        {
            AdminCommands.Message(admin, "You must target a creature, or name an online character.");
            return false;
        }

        var effects = passive
            ? target.Effects.Passives.Select(info => (info.Skill, IsPassive: true)).ToList()
            : target.Effects.Effects.Select(info => (info.Skill, IsPassive: false)).ToList();
        var pages = Math.Max(1, (effects.Count + PageSize - 1) / PageSize);
        page = Math.Clamp(page, 0, pages - 1);

        var rows = new StringBuilder();
        foreach (var (skill, _) in effects.Skip(page * PageSize).Take(PageSize))
        {
            rows.Append("<tr><td width=190><a action=\"bypass -h admin_stopbuff ")
                .Append(target.ObjectId)
                .Append(' ')
                .Append(skill.Id)
                .Append("\">")
                .Append(AdminCommands.EscapeHtml(skill.Name))
                .Append("</a></td><td width=45>")
                .Append(skill.Level)
                .Append("</td><td width=45>")
                .Append(skill.Id)
                .Append("</td></tr>");
        }

        html.Show(
            admin,
            "getbuff_skills.htm",
            new Dictionary<string, string>
            {
                ["%targetName%"] = AdminCommands.EscapeHtml(target.Name),
                ["%targetObjId%"] = target.ObjectId.ToString(CultureInfo.InvariantCulture),
                ["%buffs%"] = rows.Length == 0 ? "<center>There is no effect.</center>" : $"<table width=280>{rows}</table>",
                ["%pages%"] = Pages(page, pages, target.Name, passive),
                ["%buffsText%"] = passive ? "Hide Passives" : "Show Passives",
                ["%passives%"] = passive ? string.Empty : "_ps",
                ["%skillSize%"] = effects.Count.ToString(CultureInfo.InvariantCulture),
            });
        return true;
    }

    /// <summary>Ends the effect of one skill on the creature with the object id.</summary>
    private bool StopBuff(Player admin, string[] arguments)
    {
        if (arguments.Length < 2
            || !int.TryParse(arguments[0], out var objectId)
            || !int.TryParse(arguments[1], out var skillId))
        {
            AdminCommands.Message(admin, "Usage: //stopbuff <object id> <skill id>");
            return false;
        }

        if (world.FindObject(objectId) is not Creature target)
        {
            AdminCommands.Message(admin, $"There is no creature with the object id {objectId}.");
            return false;
        }

        if (target.Effects.FindBySkillId(skillId) is null)
        {
            AdminCommands.Message(admin, $"{target.Name} has no effect of the skill {skillId}.");
            return false;
        }

        target.Effects.StopSkillEffects(SkillFinishType.Removed, skillId);
        AdminCommands.Message(admin, $"Removed the skill {skillId} from {target.Name} ({objectId}).");
        return true;
    }

    /// <summary>Ends every effect of the creature with the object id, the passives excepted.</summary>
    private bool StopAllBuffs(Player admin, string[] arguments)
    {
        if (arguments.Length == 0 || !int.TryParse(arguments[0], out var objectId))
        {
            AdminCommands.Message(admin, "Usage: //stopallbuffs <object id>");
            return false;
        }

        if (world.FindObject(objectId) is not Creature target)
        {
            AdminCommands.Message(admin, $"There is no creature with the object id {objectId}.");
            return false;
        }

        target.Effects.StopAllEffects();
        AdminCommands.Message(admin, $"Removed all effects from {target.Name} ({objectId}).");
        return true;
    }

    /// <summary>Ends every effect of every character within the radius, the administrator excepted.</summary>
    private static bool CancelAround(Player admin, string[] arguments)
    {
        if (arguments.Length == 0 || !AdminCommands.TryParseRadius(arguments[0], out var radius))
        {
            AdminCommands.Message(admin, "Usage: //areacancel <radius>");
            return false;
        }

        var affected = WorldRegistry.GetVisibleObjectsInRange<Player>(admin, radius)
            .Where(candidate => !ReferenceEquals(candidate, admin))
            .ToList();
        foreach (var candidate in affected)
        {
            candidate.Effects.StopAllEffects();
        }

        AdminCommands.Message(admin, $"Removed the effects of {affected.Count} character(s) within {radius} units.");
        return true;
    }

    /// <summary>Clears the reuse delays of the administrator's target, or of the named character.</summary>
    private bool RemoveReuse(Player admin, string[] arguments)
    {
        var target = arguments.Length > 0
            ? AdminCommands.FindPlayer(world, string.Join(' ', arguments))
            : admin.Target as Player;
        if (target is null)
        {
            AdminCommands.Message(admin, "You must target a character, or name an online one.");
            return false;
        }

        target.ResetSkillReuse();
        AdminCommands.Message(admin, $"The reuse delays of {target.Name} are cleared.");
        return true;
    }

    private static string Pages(int page, int pages, string targetName, bool passive)
    {
        if (pages <= 1)
        {
            return string.Empty;
        }

        var command = passive ? "admin_getbuffs_ps" : "admin_getbuffs";
        var buttons = new StringBuilder("<table width=280><tr>");
        for (var index = 0; index < pages; index++)
        {
            buttons.Append("<td><a action=\"bypass -h ")
                .Append(command)
                .Append(' ')
                .Append(AdminCommands.EscapeHtml(targetName))
                .Append(' ')
                .Append(index)
                .Append("\">")
                .Append(index + 1)
                .Append("</a></td>");
        }

        return buttons.Append("</tr></table>").ToString();
    }
}
