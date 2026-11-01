#nullable enable
// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/gameserver/util/StatSet.java (getEnum, which reads a value as the name of a member of an enum) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.

using System.Globalization;

namespace L2.GameServer.Documents;

/// <summary>
/// The datapack names of an enum: one name for each member, in the member order. The reference reads an enum value with the name the datapack writes,
/// so the names are kept as written and matched without case folding. The members must number from zero in declaration order, which the constructor checks.
/// </summary>
public sealed class DatapackNames<T>
    where T : struct, Enum
{
    private readonly string[] _names;
    private readonly Dictionary<string, T> _byName;

    /// <param name="names">The datapack name of each member, in the order of the enum's declaration.</param>
    /// <exception cref="ArgumentException">The names do not match the members one to one, or a name is given twice.</exception>
    public DatapackNames(string[] names)
    {
        var members = Enum.GetValues<T>();
        if (members.Length != names.Length)
        {
            throw new ArgumentException($"{typeof(T).Name} has {members.Length} members and {names.Length} names.", nameof(names));
        }

        _names = names;
        _byName = new Dictionary<string, T>(names.Length, StringComparer.Ordinal);
        for (var index = 0; index < members.Length; index++)
        {
            if (Convert.ToInt32(members[index], CultureInfo.InvariantCulture) != index)
            {
                throw new ArgumentException($"{typeof(T).Name} must number its members from zero in declaration order.", nameof(names));
            }

            _byName.Add(names[index], members[index]);
        }
    }

    /// <summary>The datapack name of a member.</summary>
    public string NameOf(T value) => _names[Convert.ToInt32(value, CultureInfo.InvariantCulture)];

    /// <summary>Finds the member the datapack name stands for.</summary>
    public bool TryParse(string name, out T value) => _byName.TryGetValue(name, out value);

    /// <summary>Finds the member the datapack name stands for.</summary>
    /// <exception cref="InvalidDataException">The name is not a datapack name of this enum.</exception>
    public T Parse(string name) =>
        _byName.TryGetValue(name, out var value) ? value : throw new InvalidDataException($"{name} is not a {typeof(T).Name} of the datapack.");
}
