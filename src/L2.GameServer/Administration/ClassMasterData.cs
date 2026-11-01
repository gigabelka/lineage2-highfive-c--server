#nullable enable
// Ported from L2J Mobius CT 2.6, dist/game/data/scripts/ai/others/ClassMaster/ClassMaster.java (the read of config/ClassMaster.xml: the switch, the options,
// the categories they apply to, the items a change costs and gives, and the noble and hero rewards) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.GameServer.Administration;

/// <summary>An item a class change costs or gives, with its count.</summary>
public sealed record ClassMasterItem(int Id, long Count);

/// <summary>
/// One class change option of <c>ClassMaster.xml</c>: its name, the categories of characters it applies to, the items a change costs, the items it gives, and
/// whether it makes the character noble or a hero.
/// </summary>
public sealed record ClassMasterOption(
    string Name,
    IReadOnlyList<string> Categories,
    IReadOnlyList<ClassMasterItem> Conditions,
    IReadOnlyList<ClassMasterItem> Rewards,
    bool SetNoble,
    bool SetHero);

/// <summary>
/// The class master of <c>config/ClassMaster.xml</c>. The reference's file is read by its ClassMaster NPC script; the port reads the same document and serves
/// it through the voiced commands <c>.classmaster</c>, <c>.setclass</c> and <c>.noblesse</c>, because the NPC script is not ported.
/// </summary>
/// <remarks>
/// The reference stops reading when <c>classChangeEnabled</c> is false, and so does the port: a disabled file declares no option. The shipped file is disabled,
/// which is why a fresh sandbox refuses a class change until an operator turns it on.
/// </remarks>
public sealed class ClassMasterData
{
    private static readonly IReadOnlyList<ClassMasterOption> NoOptions = [];

    private ClassMasterData(bool classChangeEnabled, bool spawnClassMasters, bool showPopupWindow, IReadOnlyList<ClassMasterOption> options)
    {
        ClassChangeEnabled = classChangeEnabled;
        SpawnClassMasters = spawnClassMasters;
        ShowPopupWindow = showPopupWindow;
        Options = options;
    }

    /// <summary>Whether the class change is enabled at all.</summary>
    public bool ClassChangeEnabled { get; }

    /// <summary>The reference's <c>spawnClassMasters</c> flag. The port has no class master NPCs to spawn, so it only reports the flag.</summary>
    public bool SpawnClassMasters { get; }

    /// <summary>The reference's <c>showPopupWindow</c> flag, kept for the page the commands show.</summary>
    public bool ShowPopupWindow { get; }

    /// <summary>The options, in the file's order. Empty when the class change is disabled or the file is absent.</summary>
    public IReadOnlyList<ClassMasterOption> Options { get; }

    /// <summary>A class master that offers nothing, for a test or a run without the file.</summary>
    public static ClassMasterData Disabled { get; } = new(false, false, false, NoOptions);

    /// <summary>Reads <c>ClassMaster.xml</c> from the configuration directory. A directory without the file gives a disabled class master.</summary>
    /// <exception cref="InvalidDataException">The file is malformed.</exception>
    public static ClassMasterData Load(string configDirectory)
    {
        var path = Path.Combine(configDirectory, "ClassMaster.xml");
        if (!File.Exists(path))
        {
            return Disabled;
        }

        var root = DatapackXml.Load(path).Root ?? throw new InvalidDataException($"{path} has no root element.");
        var master = root.Element("classMaster") ?? throw new InvalidDataException($"{path} has no classMaster element.");
        var enabled = master.BoolAttribute("classChangeEnabled", false);
        var spawn = master.BoolAttribute("spawnClassMasters", false);
        var popup = master.BoolAttribute("showPopupWindow", false);
        if (!enabled)
        {
            return new ClassMasterData(false, spawn, popup, NoOptions);
        }

        var options = new List<ClassMasterOption>();
        foreach (var element in master.Elements("classChangeOption"))
        {
            var categories = element.Element("appliesTo")?.Elements("category").Select(category => category.Value.Trim()).ToList() ?? [];
            if (categories.Count == 0)
            {
                continue;
            }

            var conditions = Items(element.Element("conditions"));
            var rewardsElement = element.Element("rewards");
            var rewards = Items(rewardsElement);
            var noble = rewardsElement?.Element("setNoble") is not null;
            var hero = rewardsElement?.Element("setHero") is not null;
            options.Add(new ClassMasterOption(element.StringAttribute("name", string.Empty), categories, conditions, rewards, noble, hero));
        }

        return new ClassMasterData(true, spawn, popup, options);
    }

    private static List<ClassMasterItem> Items(XElement? parent) =>
        parent?.Elements("item")
            .Select(item => new ClassMasterItem(item.IntAttribute("id", 0), item.LongAttribute("count", 1)))
            .ToList() ?? [];
}
