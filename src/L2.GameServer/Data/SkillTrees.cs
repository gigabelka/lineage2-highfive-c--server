#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/SkillTreeData.java (the load of SkillLearn.xml: each trainer's NPC id with the class ids it teaches) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.GameServer.Data;

/// <summary>
/// The skill tree of one trainer in <c>SkillLearn.xml</c>: its NPC id, the class ids it teaches, and the element that holds the skills it teaches them,
/// which the skill-learning rules of M6a read.
/// </summary>
public sealed record SkillTree(int NpcId, IReadOnlyList<int> ClassIds, XElement Source);

/// <summary>The skill trees of the datapack, keyed by trainer NPC id.</summary>
public sealed class SkillTrees
{
    private readonly IReadOnlyDictionary<int, SkillTree> _trees;

    private SkillTrees(IReadOnlyDictionary<int, SkillTree> trees)
    {
        _trees = trees;
    }

    /// <summary>The number of trainers with a tree.</summary>
    public int Count => _trees.Count;

    /// <summary>The tree of the trainer with the NPC id, or null when the datapack has none.</summary>
    public SkillTree? Find(int npcId) => _trees.GetValueOrDefault(npcId);

    /// <summary>Reads the skill learn file.</summary>
    /// <exception cref="InvalidDataException">The file is malformed, or a trainer is listed twice.</exception>
    public static SkillTrees Load(string file)
    {
        var root = DatapackXml.Load(file).Root ?? throw new InvalidDataException($"{file} has no root element.");
        var trees = new Dictionary<int, SkillTree>();
        foreach (var element in root.Elements("npc"))
        {
            var classIds = element.Elements("classId")
                .Select(classId => int.Parse(classId.Value.Trim(), NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture))
                .ToList();
            var tree = new SkillTree(element.IntAttribute("id"), classIds, element);
            if (!trees.TryAdd(tree.NpcId, tree))
            {
                throw new InvalidDataException($"{file}: the trainer {tree.NpcId} is listed twice.");
            }
        }

        return new SkillTrees(trees);
    }
}
