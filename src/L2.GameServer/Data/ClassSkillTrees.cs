#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/SkillTreeData.java (the load of the class skill trees, of which the automatically learned skills are read) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Xml;

namespace L2.GameServer.Data;

/// <summary>
/// One skill of a class skill tree: the skill and its level, the character level it is open at, whether the character learns it by itself at that level
/// (<c>autoGet</c>), and whether a trainer teaches it (<c>learnedByNpc</c>). The learning of a class takes both kinds, as the reference does.
/// </summary>
public sealed record ClassSkillEntry(int SkillId, int SkillLevel, int GetLevel, bool AutoGet, bool LearnedByNpc);

/// <summary>
/// The class skill trees of the datapack, keyed by the class id. A class has one tree; the trees of the classes it descends from are read through the class
/// table. The trainers' trees of <c>SkillLearn.xml</c> are a different thing and are read by <see cref="SkillTrees"/>.
/// </summary>
public sealed class ClassSkillTrees
{
    private static readonly IReadOnlyList<ClassSkillEntry> None = [];

    private readonly IReadOnlyDictionary<int, IReadOnlyList<ClassSkillEntry>> _trees;

    private ClassSkillTrees(IReadOnlyDictionary<int, IReadOnlyList<ClassSkillEntry>> trees)
    {
        _trees = trees;
    }

    /// <summary>The number of classes with a tree.</summary>
    public int Count => _trees.Count;

    /// <summary>The entries of the class's own tree, or an empty list when the class has none.</summary>
    public IReadOnlyList<ClassSkillEntry> Find(int classId) => _trees.GetValueOrDefault(classId) ?? None;

    /// <summary>
    /// Reads every class skill tree under a directory, in any subfolder. A file that holds other kinds of tree (the pledge's, the fishing) is passed over,
    /// because only the <c>classSkillTree</c> type is read here.
    /// </summary>
    /// <exception cref="InvalidDataException">A class tree file is malformed, or fails the schema it names.</exception>
    public static ClassSkillTrees Load(string directory)
    {
        var trees = new Dictionary<int, List<ClassSkillEntry>>();
        foreach (var file in Directory.EnumerateFiles(directory, "*.xml", SearchOption.AllDirectories).Order(StringComparer.Ordinal))
        {
            var root = DatapackXml.Load(file).Root ?? throw new InvalidDataException($"{file} has no root element.");
            foreach (var tree in root.Elements("skillTree").Where(tree => tree.StringAttribute("type") == "classSkillTree"))
            {
                var classId = tree.IntAttribute("classId");
                if (!trees.TryGetValue(classId, out var entries))
                {
                    entries = [];
                    trees[classId] = entries;
                }

                foreach (var skill in tree.Elements("skill"))
                {
                    var entry = new ClassSkillEntry(
                        skill.IntAttribute("skillId"),
                        skill.IntAttribute("skillLevel"),
                        skill.IntAttribute("getLevel"),
                        skill.BoolAttribute("autoGet", defaultValue: false),
                        skill.BoolAttribute("learnedByNpc", defaultValue: false));
                    // The datapack lists a skill of a class twice in places (the fortune seeker's 923 at level 1 is one). Both entries are kept: the
                    // learning takes the highest level each skill reaches, so a repeated entry changes nothing.
                    entries.Add(entry);
                }
            }
        }

        return new ClassSkillTrees(trees.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<ClassSkillEntry>)pair.Value));
    }
}
