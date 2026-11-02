#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/handlers/chat/commands/admin/AdminSkill.java (the editor of a character's skills, the list of the class
// trees, the addition and removal of a skill, and the giving of every skill a class opens) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Text;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Handlers;
using L2.GameServer.Skills;
using L2.GameServer.World;

namespace L2.GameServer.Administration;

/// <summary>
/// The skills of a character: <c>//show_skills</c> opens the editor, <c>//skill_list</c> and its race and class pages browse the datapack's class trees,
/// <c>//add_skill</c> and <c>//remove_skill</c> change one skill, and <c>//give_all_skills</c> gives the character every skill its class opens at its level.
/// </summary>
/// <remarks>
/// The reference's <c>//get_skills</c> and <c>//reset_skills</c> swap the administrator's own skill list for the target's and restore it afterwards. The port does
/// not keep the stored copy, so it does not serve those two commands; the difference is recorded in <c>docs/administration.md</c>.
/// </remarks>
public sealed class AdminSkill(WorldRegistry world, GameData data, AdminHtml html) : IAdminCommandHandler
{
    /// <summary>The number of skills, races or classes one page lists.</summary>
    private const int PageSize = 10;

    private static readonly string[] CommandNames =
    [
        "admin_show_skills",
        "admin_remove_skills",
        "admin_skill_list",
        "admin_skill_race",
        "admin_skill_class",
        "admin_skill_add_list",
        "admin_add_skill",
        "admin_remove_skill",
        "admin_remove_all_skills",
        "admin_give_all_skills",
    ];

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player)
    {
        var (token, arguments) = AdminCommands.Split(command);
        return token.ToLowerInvariant() switch
        {
            "admin_show_skills" => ShowPage(player),
            "admin_remove_skills" => ShowRemoval(player, arguments),
            "admin_skill_list" => ShowRaces(player),
            "admin_skill_race" => ShowClasses(player, arguments),
            "admin_skill_class" => ShowClassSkills(player, arguments),
            "admin_skill_add_list" => ShowSkillLevels(player, arguments),
            "admin_add_skill" => AddSkill(player, arguments),
            "admin_remove_skill" => RemoveSkill(player, arguments),
            "admin_remove_all_skills" => RemoveAllSkills(player),
            "admin_give_all_skills" => GiveAllSkills(player),
            _ => false,
        };
    }

    /// <summary>The page of the character whose skills are edited.</summary>
    private bool ShowPage(Player admin)
    {
        if (admin.Target is not Player target)
        {
            AdminCommands.Message(admin, "You must target a character.");
            return false;
        }

        html.Show(
            admin,
            "charskills.htm",
            new Dictionary<string, string>
            {
                ["%name%"] = AdminCommands.EscapeHtml(target.Name),
                ["%level%"] = target.Level.ToString(CultureInfo.InvariantCulture),
                ["%class%"] = AdminCommands.EscapeHtml(PlayerClasses.Get(target.ClassId).Name),
            });
        return true;
    }

    /// <summary>The list of the skills the target knows, each removeable by a link.</summary>
    private static bool ShowRemoval(Player admin, string[] arguments)
    {
        if (admin.Target is not Player target)
        {
            AdminCommands.Message(admin, "You must target a character.");
            return false;
        }

        var page = arguments.Length > 0 && int.TryParse(arguments[0], out var requested) ? requested : 0;
        var known = target.KnownSkills.OrderBy(skill => skill.Id).ToList();
        var pages = Math.Max(1, (known.Count + PageSize - 1) / PageSize);
        page = Math.Clamp(page, 0, pages - 1);

        var rows = new StringBuilder();
        foreach (var skill in known.Skip(page * PageSize).Take(PageSize))
        {
            rows.Append("<tr><td><a action=\"bypass -h admin_remove_skill ")
                .Append(skill.Id)
                .Append("\">")
                .Append(AdminCommands.EscapeHtml(skill.Name))
                .Append("</a></td><td>")
                .Append(skill.Level)
                .Append("</td><td>")
                .Append(skill.Id)
                .Append("</td></tr>");
        }

        var tabs = new StringBuilder();
        for (var index = 0; index < pages; index++)
        {
            tabs.Append("<td><a action=\"bypass -h admin_remove_skills ")
                .Append(index)
                .Append("\">Page ")
                .Append(index + 1)
                .Append("</a></td>");
        }

        var pageHtml = new StringBuilder("<html><body><table width=270><tr><td width=40><button value=\"Main\" action=\"bypass admin_admin\" width=45 height=21 back=\"L2UI_ct1.button_df\" fore=\"L2UI_ct1.button_df\"></td>")
            .Append("<td width=180><center>Editing <font color=\"LEVEL\">")
            .Append(AdminCommands.EscapeHtml(target.Name))
            .Append("</font></center></td><td width=40><button value=\"Back\" action=\"bypass -h admin_show_skills\" width=45 height=21 back=\"L2UI_ct1.button_df\" fore=\"L2UI_ct1.button_df\"></td></tr></table>")
            .Append("<br><center>Click on the skill you wish to remove:</center><br><center><table><tr>")
            .Append(tabs)
            .Append("</tr></table></center><br><table width=270><tr><td width=150>Name:</td><td width=60>Level:</td><td width=45>Id:</td></tr>")
            .Append(rows.Length == 0 ? "<tr><td>The character knows no skill.</td></tr>" : rows)
            .Append("</table><br><center><button value=\"Back\" action=\"bypass -h admin_current_player\" width=45 height=21 back=\"L2UI_ct1.button_df\" fore=\"L2UI_ct1.button_df\"></center></body></html>");

        admin.Notifier?.SendHtml(pageHtml.ToString());
        return true;
    }

    /// <summary>The races whose class trees are not empty.</summary>
    private bool ShowRaces(Player admin)
    {
        var rows = new StringBuilder();
        foreach (var race in PlayerClasses.All.Select(playerClass => playerClass.Race).Distinct().Order())
        {
            if (!PlayerClasses.All.Any(playerClass => playerClass.Race == race && data.Registries.ClassSkillTrees.Find(playerClass.Id).Count > 0))
            {
                continue;
            }

            rows.Append("<tr><td><a action=\"bypass -h admin_skill_race ")
                .Append(race)
                .Append("\">")
                .Append(race)
                .Append("</a></td></tr>");
        }

        html.Show(admin, "charskills_add.htm", new Dictionary<string, string> { ["%racelist%"] = rows.ToString() });
        return true;
    }

    /// <summary>The classes of a race whose trees are not empty.</summary>
    private bool ShowClasses(Player admin, string[] arguments)
    {
        if (arguments.Length == 0 || !Enum.TryParse<Race>(arguments[0], ignoreCase: true, out var race))
        {
            return ShowRaces(admin);
        }

        var rows = new StringBuilder();
        foreach (var playerClass in PlayerClasses.All.Where(playerClass => playerClass.Race == race).OrderBy(playerClass => playerClass.Id))
        {
            if (data.Registries.ClassSkillTrees.Find(playerClass.Id).Count == 0)
            {
                continue;
            }

            rows.Append("<tr><td><a action=\"bypass -h admin_skill_class ")
                .Append(playerClass.Id)
                .Append("\">")
                .Append(AdminCommands.EscapeHtml(playerClass.Name))
                .Append("</a></td></tr>");
        }

        html.Show(
            admin,
            "charskills_race.htm",
            new Dictionary<string, string>
            {
                ["%racename%"] = race.ToString(),
                ["%classlist%"] = rows.ToString(),
            });
        return true;
    }

    /// <summary>The skills of a class, at their first level, a page at a time.</summary>
    private bool ShowClassSkills(Player admin, string[] arguments)
    {
        if (arguments.Length == 0 || !int.TryParse(arguments[0], out var classId) || PlayerClasses.Find(classId) is null)
        {
            return ShowRaces(admin);
        }

        var page = arguments.Length > 1 && int.TryParse(arguments[1], out var requested) ? requested : 0;
        var ids = ClassSkills(classId);
        var pages = Math.Max(1, (ids.Count + PageSize - 1) / PageSize);
        page = Math.Clamp(page, 0, pages - 1);

        var rows = new StringBuilder();
        foreach (var skillId in ids.Skip(page * PageSize).Take(PageSize))
        {
            var name = world.SkillTable.Find(skillId, 1)?.Name ?? $"Skill {skillId}";
            rows.Append("<tr><td><a action=\"bypass -h admin_skill_add_list ")
                .Append(classId)
                .Append(' ')
                .Append(skillId)
                .Append("\">")
                .Append(AdminCommands.EscapeHtml(name))
                .Append(" (")
                .Append(skillId)
                .Append(")</a></td></tr>");
        }

        html.Show(
            admin,
            "charskills_class.htm",
            new Dictionary<string, string>
            {
                ["%classname%"] = AdminCommands.EscapeHtml(PlayerClasses.Get(classId).Name),
                ["%skilllist%"] = $"<table width=295>{rows}</table>",
                ["%pages%"] = Pages("admin_skill_class", classId.ToString(CultureInfo.InvariantCulture), page, pages),
            });
        return true;
    }

    /// <summary>The levels of one skill of a class, each addable by a link.</summary>
    private bool ShowSkillLevels(Player admin, string[] arguments)
    {
        if (arguments.Length < 2 || !int.TryParse(arguments[0], out var classId) || !int.TryParse(arguments[1], out var skillId))
        {
            return ShowRaces(admin);
        }

        var page = arguments.Length > 2 && int.TryParse(arguments[2], out var requested) ? requested : 0;
        var levels = TreeEntries(classId)
            .Where(entry => entry.SkillId == skillId)
            .Select(entry => entry.SkillLevel)
            .Distinct()
            .Order()
            .ToList();
        var pages = Math.Max(1, (levels.Count + PageSize - 1) / PageSize);
        page = Math.Clamp(page, 0, pages - 1);

        var rows = new StringBuilder();
        foreach (var level in levels.Skip(page * PageSize).Take(PageSize))
        {
            var name = world.SkillTable.Find(skillId, level)?.Name ?? $"Skill {skillId}";
            rows.Append("<tr><td><a action=\"bypass -h admin_add_skill ")
                .Append(skillId)
                .Append(' ')
                .Append(level)
                .Append("\">")
                .Append(AdminCommands.EscapeHtml(name))
                .Append(" (")
                .Append(level)
                .Append(")</a></td></tr>");
        }

        html.Show(
            admin,
            "charskills_add_list.htm",
            new Dictionary<string, string>
            {
                ["%classId%"] = classId.ToString(CultureInfo.InvariantCulture),
                ["%skillid%"] = skillId.ToString(CultureInfo.InvariantCulture),
                ["%skilllist%"] = $"<table width=295>{rows}</table>",
                ["%pages%"] = Pages("admin_skill_add_list", $"{classId} {skillId}", page, pages),
            });
        return true;
    }

    private bool AddSkill(Player admin, string[] arguments)
    {
        if (admin.Target is not Player target)
        {
            AdminCommands.Message(admin, "You must target a character.");
            return false;
        }

        if (arguments.Length == 0 || !int.TryParse(arguments[0], out var skillId))
        {
            AdminCommands.Message(admin, "Usage: //add_skill <skill id> <level>");
            return false;
        }

        var level = 1;
        if (arguments.Length > 1 && !int.TryParse(arguments[1], out level))
        {
            AdminCommands.Message(admin, "Specify a valid skill level.");
            return false;
        }

        if (world.SkillTable.Find(skillId, level) is not { } skill)
        {
            AdminCommands.Message(admin, $"The skill {skillId} has no level {level}.");
            return false;
        }

        skill.EnsureEffects();
        target.LearnSkill(skill);
        if (skill.IsPassive)
        {
            skill.ApplyEffects(target, target, self: false, passive: true, instant: false, abnormalTime: 0);
        }

        target.Notifier?.SendSkillList();
        target.Notifier?.SendUserInfo();
        AdminCommands.Message(admin, $"Gave {target.Name} the skill {skill.Name} ({skillId}) at level {level}.");
        AdminCommands.Message(target, $"An administrator gave you the skill {skill.Name} ({skillId}) at level {level}.");
        return true;
    }

    private static bool RemoveSkill(Player admin, string[] arguments)
    {
        if (admin.Target is not Player target)
        {
            AdminCommands.Message(admin, "You must target a character.");
            return false;
        }

        if (arguments.Length == 0 || !int.TryParse(arguments[0], out var skillId))
        {
            AdminCommands.Message(admin, "Usage: //remove_skill <skill id>");
            return false;
        }

        if (target.FindSkill(skillId) is null)
        {
            AdminCommands.Message(admin, $"{target.Name} does not know the skill {skillId}.");
            return false;
        }

        target.Effects.StopPassive(skillId);
        target.ForgetSkill(skillId);
        target.Notifier?.SendSkillList();
        target.Notifier?.SendUserInfo();
        AdminCommands.Message(admin, $"Removed the skill {skillId} from {target.Name}.");
        return true;
    }

    private static bool RemoveAllSkills(Player admin)
    {
        if (admin.Target is not Player target)
        {
            AdminCommands.Message(admin, "You must target a character.");
            return false;
        }

        var skills = target.KnownSkills.Select(skill => skill.Id).ToList();
        foreach (var skillId in skills)
        {
            target.Effects.StopPassive(skillId);
            target.ForgetSkill(skillId);
        }

        target.Notifier?.SendSkillList();
        target.Notifier?.SendUserInfo();
        AdminCommands.Message(admin, $"Removed all {skills.Count} skill(s) from {target.Name}.");
        AdminCommands.Message(target, "An administrator removed all your skills.");
        return true;
    }

    private bool GiveAllSkills(Player admin)
    {
        if (admin.Target is not Player target)
        {
            AdminCommands.Message(admin, "You must target a character.");
            return false;
        }

        var learned = ClassSkillLearning.LearnClassSkills(target, data.Registries.ClassSkillTrees, world.SkillTable);
        target.Notifier?.SendSkillList();
        target.Notifier?.SendUserInfo();
        AdminCommands.Message(admin, $"Gave {learned} skill(s) to {target.Name}.");
        AdminCommands.Message(target, $"An administrator gave you {learned} skill(s).");
        return true;
    }

    /// <summary>The skill ids of the class's own tree and of the trees of the classes above it.</summary>
    private SortedSet<int> ClassSkills(int classId) =>
        [.. TreeEntries(classId).Select(entry => entry.SkillId)];

    /// <summary>The entries of the class's tree and of the trees of the classes above it.</summary>
    private List<ClassSkillEntry> TreeEntries(int classId)
    {
        var entries = new List<ClassSkillEntry>();
        for (int? current = classId; current is int id; current = PlayerClasses.Find(id)?.ParentId)
        {
            entries.AddRange(data.Registries.ClassSkillTrees.Find(id));
        }

        return entries;
    }

    private static string Pages(string command, string parameters, int page, int pages)
    {
        if (pages <= 1)
        {
            return string.Empty;
        }

        var buttons = new StringBuilder("<table width=280><tr>");
        for (var index = 0; index < pages; index++)
        {
            buttons.Append("<td><a action=\"bypass -h ")
                .Append(command)
                .Append(' ')
                .Append(parameters)
                .Append(' ')
                .Append(index)
                .Append("\">")
                .Append(index + 1)
                .Append("</a></td>");
        }

        return buttons.Append("</tr></table>").ToString();
    }
}
