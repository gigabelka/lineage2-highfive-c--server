using System.Globalization;
using System.Xml.Linq;
using L2.GameServer.Data;

namespace L2.GameServer.Tests.Support;

/// <summary>
/// A monster's template for the tests: the stats block the reference's <c>NpcData</c> reads, with no skills, drops or AI. Only the walk and run speeds
/// are given by the caller, and the rest is fixed, so a test reads the same numbers every time.
/// </summary>
internal static class NpcFixtures
{
    /// <summary>A monster's template. The clans, when given, are the names of its AI clan list, such as ORC or ALL.</summary>
    public static NpcTemplate Template(int id, int level = 40, string type = "Monster", double walk = 80, double run = 174, params string[] clans)
    {
        var name = $"Test monster {id}";
        var walkText = walk.ToString(CultureInfo.InvariantCulture);
        var runText = run.ToString(CultureInfo.InvariantCulture);
        var clanList = clans.Length == 0 ? string.Empty : $"<ai><clanList>{string.Concat(clans.Select(clan => $"<clan>{clan}</clan>"))}</clanList></ai>";
        var source = XElement.Parse($"""
            <npc id="{id}" level="{level}" type="{type}" name="{name}">
              {clanList}
              <stats>
                <vitals hp="1000" hpRegen="4.5" mp="500" mpRegen="1.8" />
                <attack physical="150" magical="120" random="30" critical="4" accuracy="4" attackSpeed="253" type="SWORD" range="40" />
                <defence physical="150" magical="100" />
                <attribute><defence fire="0" water="0" wind="0" earth="0" holy="0" dark="0" /></attribute>
                <speed>
                  <walk ground="{walkText}" />
                  <run ground="{runText}" />
                </speed>
              </stats>
            </npc>
            """);
        return new NpcTemplate(id, name, type, level, source);
    }

    /// <summary>
    /// A monster's template with its AI attributes, its skill list and its drop list, for the AI tests. Each drop is an item and the chance of its group, which
    /// holds that one item at a hundred percent of the group.
    /// </summary>
    public static NpcTemplate Mob(
        int id,
        string type = "Monster",
        int aggroRange = 0,
        int clanHelpRange = 0,
        bool aggressive = false,
        string[]? clans = null,
        (int Id, int Level)[]? skills = null,
        (int ItemId, double Chance)[]? drops = null)
    {
        var name = $"Test mob {id}";
        var clanList = clans is null || clans.Length == 0 ? string.Empty : string.Concat(clans.Select(clan => $"<clan>{clan}</clan>"));
        var skillList = skills is null ? string.Empty : string.Concat(skills.Select(skill => $"<skill id=\"{skill.Id}\" level=\"{skill.Level}\" />"));
        var dropList = drops is null
            ? string.Empty
            : string.Concat(drops.Select(drop => $"<drop><group chance=\"{drop.Chance.ToString(CultureInfo.InvariantCulture)}\"><item id=\"{drop.ItemId}\" min=\"1\" max=\"1\" chance=\"100\" /></group></drop>"));
        var source = XElement.Parse($"""
            <npc id="{id}" level="40" type="{type}" name="{name}">
              <stats>
                <vitals hp="1000" hpRegen="4.5" mp="500" mpRegen="1.8" />
                <attack physical="150" magical="120" random="30" critical="4" accuracy="4" attackSpeed="253" type="SWORD" range="40" />
                <defence physical="150" magical="100" />
                <attribute><defence fire="0" water="0" wind="0" earth="0" holy="0" dark="0" /></attribute>
                <speed>
                  <walk ground="80" />
                  <run ground="174" />
                </speed>
              </stats>
              <ai type="FIGHTER" aggroRange="{aggroRange}" clanHelpRange="{clanHelpRange}" isAggressive="{(aggressive ? "true" : "false")}">
                <clanList>{clanList}</clanList>
              </ai>
              <skillList>{skillList}</skillList>
              <dropLists>{dropList}</dropLists>
            </npc>
            """);
        return new NpcTemplate(id, name, type, 40, source);
    }

    /// <summary>A monster's template of the given race, as the template's <c>race</c> element writes it, such as UNDEAD.</summary>
    public static NpcTemplate TemplateOfRace(int id, string race, int level = 40)
    {
        var template = Template(id, level);
        var source = new XElement(template.Source);
        source.Add(new XElement("race", race));
        return new NpcTemplate(id, template.Name, template.Type, level, source);
    }
}
