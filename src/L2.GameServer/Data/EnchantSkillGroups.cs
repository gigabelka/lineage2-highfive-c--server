#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/data/xml/EnchantSkillGroupsData.java (the parse of the groups and their enchant details; the route size that the skill document asks for) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using L2.Commons.Xml;
using L2.GameServer.Documents;

namespace L2.GameServer.Data;

/// <summary>
/// The enchant groups of <c>data/EnchantSkillGroups.xml</c>. Each group lists the enchant steps that a skill route takes. A group id written twice
/// adds its steps to the first group with that id, as the reference does.
/// </summary>
public sealed class EnchantSkillGroups : IEnchantSkillGroups
{
    private readonly Dictionary<int, List<StatSet>> _groups;

    private EnchantSkillGroups(Dictionary<int, List<StatSet>> groups)
    {
        _groups = groups;
    }

    /// <summary>The number of groups loaded.</summary>
    public int Count => _groups.Count;

    /// <summary>Reads the file at <paramref name="path"/>, which the datapack checks against its schema.</summary>
    /// <exception cref="InvalidDataException">The file does not match its schema or holds a malformed group.</exception>
    public static EnchantSkillGroups Load(string path)
    {
        var root = DatapackXml.Load(path).Root ?? throw new InvalidDataException($"{path} has no root element.");
        var groups = new Dictionary<int, List<StatSet>>();
        foreach (var group in root.Elements("group"))
        {
            var id = group.IntAttribute("id");
            if (!groups.TryGetValue(id, out var details))
            {
                details = [];
                groups.Add(id, details);
            }

            foreach (var enchant in group.Elements("enchant"))
            {
                var set = new StatSet();
                foreach (var attribute in enchant.Attributes())
                {
                    set.Set(attribute.Name.LocalName, attribute.Value);
                }

                details.Add(set);
            }
        }

        return new EnchantSkillGroups(groups);
    }

    /// <inheritdoc />
    public int? GroupSize(int groupId) => _groups.TryGetValue(groupId, out var details) ? details.Count : null;
}
