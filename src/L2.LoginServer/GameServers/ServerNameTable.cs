// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/loginserver/data/GameServerTable.java (servername.xml) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Globalization;
using System.Xml.Linq;
using L2.Commons.Xml;

namespace L2.LoginServer.GameServers;

/// <summary>The names of the game server ids, from <c>data/servername.xml</c>. The ids are the registry's id range.</summary>
public sealed class ServerNameTable
{
    private readonly SortedDictionary<int, string> _names;

    public ServerNameTable(IEnumerable<KeyValuePair<int, string>> names) => _names = new SortedDictionary<int, string>(names.ToDictionary(pair => pair.Key, pair => pair.Value));

    /// <summary>The ids in ascending order.</summary>
    public IReadOnlyList<int> Ids => _names.Keys.ToArray();

    /// <summary>The name of an id, or <c>null</c> when the id is not in the file.</summary>
    public string? NameOf(int id) => _names.GetValueOrDefault(id);

    /// <summary>Reads <c>&lt;server id="1" name="Bartz" /&gt;</c> elements under the root.</summary>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    public static ServerNameTable Load(string path)
    {
        var document = DatapackXml.Load(path);
        var names = document.Root!.Elements("server").Select(element => new KeyValuePair<int, string>(
            int.Parse((string?)element.Attribute("id") ?? throw new FormatException("A server element has no id."), NumberStyles.None, CultureInfo.InvariantCulture),
            (string?)element.Attribute("name") ?? throw new FormatException("A server element has no name.")));
        return new ServerNameTable(names);
    }
}
