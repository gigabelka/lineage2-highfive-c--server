#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/ai/others/ClassMaster/ClassMaster.java (the setclass and setnoble events: the class the character may
// become, the option that applies, the items it costs and gives, and the noble status) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Text;
using L2.GameServer.Actors;
using L2.GameServer.Data;
using L2.GameServer.Handlers;
using L2.GameServer.Skills;
using L2.GameServer.World;
using Microsoft.Extensions.Logging;

namespace L2.GameServer.Administration;

/// <summary>
/// The class master as voiced commands: <c>.classmaster</c> lists the classes the character may become, <c>.setclass &lt;class id&gt; [option]</c> changes its
/// class, and <c>.noblesse</c> makes it noble. The options and their prices are read from <c>config/ClassMaster.xml</c>.
/// </summary>
/// <remarks>
/// The reference's class master is an NPC with a dialog. The port has no class master NPC, so the same logic is served by chat commands, as the plan asks. A
/// character may change only to a class of its own race that descends from its current class; the level gates are the reference's. The new class's skills are
/// learned at once, which the reference does only when its automatic learning is on; the hero reward is not ported, and an option that grants it says so.
/// </remarks>
public sealed class ClassMasterCommands(
    ClassMasterData master,
    GameData data,
    WorldRegistry world,
    ILogger<ClassMasterCommands> logger) : IVoicedCommandHandler
{
    private static readonly string[] CommandNames = ["classmaster", "setclass", "noblesse"];

    /// <summary>The level a character needs before <c>.noblesse</c> makes it noble, as the reference's setnoble event asks.</summary>
    private const int NobleLevel = 75;

    public IReadOnlyList<string> Keys => CommandNames;

    public bool OnCommand(string command, Player player, string parameters)
    {
        return command.ToLowerInvariant() switch
        {
            "classmaster" => ShowPage(player),
            "setclass" => SetClass(player, parameters),
            "noblesse" => Noblesse(player),
            _ => false,
        };
    }

    /// <summary>Lists the classes the character may become, each with the option that applies to it.</summary>
    private bool ShowPage(Player player)
    {
        if (!master.ClassChangeEnabled)
        {
            AdminCommands.Message(player, "The class change is disabled in config/ClassMaster.xml.");
            return true;
        }

        var rows = new StringBuilder();
        foreach (var target in AvailableClasses(player))
        {
            foreach (var option in OptionsFor(player, target.Id))
            {
                rows.Append("<tr><td><a action=\"bypass .setclass ")
                    .Append(target.Id)
                    .Append(' ')
                    .Append(Index(option))
                    .Append("\">")
                    .Append(AdminCommands.EscapeHtml(target.Name))
                    .Append("</a></td><td>")
                    .Append(AdminCommands.EscapeHtml(string.IsNullOrEmpty(option.Name) ? "Free" : option.Name))
                    .Append("</td></tr>");
            }
        }

        var html = new StringBuilder("<html><body><center><font color=\"LEVEL\">Class Master</font><br><br>")
            .Append("You are a ")
            .Append(AdminCommands.EscapeHtml(PlayerClasses.Get(player.ClassId).Name))
            .Append(" of level ")
            .Append(player.Level)
            .Append(".<br><br><table width=280><tr><td>Class</td><td>Option</td></tr>")
            .Append(rows.Length == 0 ? "<tr><td>No class change is open to you at this level.</td></tr>" : rows)
            .Append("</table><br><br><a action=\"bypass .noblesse\">Become noble</a>")
            .Append("</center></body></html>");
        player.Notifier?.SendHtml(html.ToString());
        return true;
    }

    /// <summary>Changes the class, after checking the gate, the option and the items it costs.</summary>
    private bool SetClass(Player player, string parameters)
    {
        if (!master.ClassChangeEnabled)
        {
            AdminCommands.Message(player, "The class change is disabled in config/ClassMaster.xml.");
            return false;
        }

        var parts = parameters.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0 || !int.TryParse(parts[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out var classId))
        {
            AdminCommands.Message(player, "Usage: .setclass <class id> [option]");
            return false;
        }

        var target = PlayerClasses.Find(classId);
        if (target is null || target.Race != player.Race || !IsDescendant(player.ClassId, classId) || !CanChange(player, classId))
        {
            AdminCommands.Message(player, "That class change is not open to your character.");
            return false;
        }

        var options = OptionsFor(player, classId).ToList();
        if (options.Count == 0)
        {
            AdminCommands.Message(player, "No class change option applies to your character.");
            return false;
        }

        ClassMasterOption option;
        if (parts.Length > 1 && int.TryParse(parts[1], out var index) && index >= 0 && index < master.Options.Count)
        {
            option = master.Options[index];
            if (!options.Contains(option))
            {
                AdminCommands.Message(player, "That option does not apply to this class change.");
                return false;
            }
        }
        else if (options.Count == 1)
        {
            option = options[0];
        }
        else
        {
            AdminCommands.Message(player, "Several options apply; give the one you want, as .setclass <class id> <option>.");
            return false;
        }

        var template = data.Templates.Find(classId);
        if (template is null)
        {
            AdminCommands.Message(player, $"The datapack has no template for class {classId}.");
            return false;
        }

        foreach (var condition in option.Conditions)
        {
            if (data.Items.Find(condition.Id) is null)
            {
                AdminCommands.Message(player, $"The option costs item {condition.Id}, which the datapack does not hold.");
                return false;
            }

            if (player.Inventory.GetItemCount(condition.Id) < condition.Count)
            {
                AdminCommands.Message(player, $"The option costs {condition.Count} x item {condition.Id}; you do not have enough.");
                return false;
            }
        }

        foreach (var reward in option.Rewards)
        {
            if (data.Items.Find(reward.Id) is null)
            {
                AdminCommands.Message(player, $"The option gives item {reward.Id}, which the datapack does not hold.");
                return false;
            }
        }

        foreach (var condition in option.Conditions)
        {
            player.Inventory.ConsumeItem(condition.Id, condition.Count);
        }

        foreach (var reward in option.Rewards)
        {
            player.Inventory.AddItem(data.Items.Find(reward.Id)!, reward.Count);
        }

        if (option.SetNoble)
        {
            player.IsNoble = true;
        }

        if (option.SetHero)
        {
            AdminCommands.Message(player, "The option also grants hero status, which this port does not have; only the class change and the other rewards are applied.");
        }

        player.ChangeClass(classId, template, data.LevelUps);
        var learned = ClassSkillLearning.LearnClassSkills(player, data.Registries.ClassSkillTrees, world.SkillTable);
        player.Notifier?.SendItems();
        player.Notifier?.SendSkillList();
        player.Notifier?.SendUserInfo();
        logger.LogInformation(
            "{Character} ({ObjectId}) changed class to {ClassId} with the option {Option} and learned {Skills} skill(s).",
            player.Name,
            player.ObjectId,
            classId,
            option.Name,
            learned);
        AdminCommands.Message(player, $"You are now a {target.Name} and learned {learned} skill(s).");
        return true;
    }

    /// <summary>Makes a character of level 75 or more noble, as the reference's setnoble event does.</summary>
    private static bool Noblesse(Player player)
    {
        if (player.IsNoble)
        {
            AdminCommands.Message(player, "You are noble already.");
            return true;
        }

        if (player.Level < NobleLevel)
        {
            AdminCommands.Message(player, $"You must reach level {NobleLevel} before you may become noble.");
            return false;
        }

        player.IsNoble = true;
        player.Notifier?.SendUserInfo();
        AdminCommands.Message(player, "You are noble now.");
        return true;
    }

    /// <summary>The classes of the character's race that descend from its class and whose change is open at its level.</summary>
    private IEnumerable<PlayerClassInfo> AvailableClasses(Player player) =>
        PlayerClasses.All
            .Where(target => target.Race == player.Race && target.Id != player.ClassId)
            .Where(target => IsDescendant(player.ClassId, target.Id) && CanChange(player, target.Id))
            .Where(target => OptionsFor(player, target.Id).Any())
            .OrderBy(target => target.Id);

    /// <summary>The options whose categories hold the character's class.</summary>
    private IEnumerable<ClassMasterOption> OptionsFor(Player player, int targetClassId) =>
        master.Options.Where(option => option.Categories.Any(category => InCategory(category, player.ClassId)))
            .Where(_ => targetClassId != player.ClassId);

    /// <summary>Whether the target class descends from the character's class, through the class table's parent chain.</summary>
    private static bool IsDescendant(int ancestorId, int classId)
    {
        for (var current = PlayerClasses.Find(classId)?.ParentId; current is int parent; current = PlayerClasses.Find(parent)?.ParentId)
        {
            if (parent == ancestorId)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>The reference's level and group gate for a class change.</summary>
    private bool CanChange(Player player, int targetClassId)
    {
        var first = InCategory("FIRST_CLASS_GROUP", player.ClassId);
        var second = InCategory("SECOND_CLASS_GROUP", player.ClassId);
        var third = InCategory("THIRD_CLASS_GROUP", player.ClassId);
        if ((first || second) && player.Level >= 40)
        {
            return InCategory("THIRD_CLASS_GROUP", targetClassId) || (first && InCategory("SECOND_CLASS_GROUP", targetClassId));
        }

        if (first && player.Level >= 20)
        {
            return InCategory("SECOND_CLASS_GROUP", targetClassId);
        }

        return third && player.Level >= 76 && InCategory("FOURTH_CLASS_GROUP", targetClassId);
    }

    private bool InCategory(string category, int classId) => data.Registries.Categories.Find(category)?.ClassIds.Contains(classId) == true;

    /// <summary>The index of the option in the file, which the page uses to name it.</summary>
    private int Index(ClassMasterOption option)
    {
        for (var index = 0; index < master.Options.Count; index++)
        {
            if (ReferenceEquals(master.Options[index], option))
            {
                return index;
            }
        }

        return -1;
    }
}
