// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/util/IXmlReader.java (the attribute readers parseInteger, parseLong, parseDouble, parseBoolean, parseString and parseEnum) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml;
using System.Xml.Linq;

namespace L2.Commons.Xml;

/// <summary>
/// The typed attribute readers of the datapack: the port's counterpart of the <c>parse*</c> helpers of <c>IXmlReader</c>, which read a node's
/// attributes. An absent attribute takes the default when the overload gives one, and is an error otherwise.
/// </summary>
/// <remarks>
/// A present attribute that does not read as its type is always an error. The reference returns the default for an unknown enum name and reads any
/// other text as false or as a failed number, which hides a broken file. The datapack's values are typed by its schemas, so a value that breaks its type
/// means the file is broken. Each error names the file, the line and the element.
/// </remarks>
public static class XmlElementExtensions
{
    /// <summary>The value of a required string attribute.</summary>
    /// <exception cref="InvalidDataException">The attribute is absent.</exception>
    public static string StringAttribute(this XElement element, string name) => Required(element, name).Value;

    /// <summary>The value of a string attribute, or <paramref name="defaultValue"/> when it is absent.</summary>
    public static string StringAttribute(this XElement element, string name, string defaultValue) => element.Attribute(name)?.Value ?? defaultValue;

    /// <summary>The value of a required integer attribute.</summary>
    /// <exception cref="InvalidDataException">The attribute is absent or is not an integer.</exception>
    public static int IntAttribute(this XElement element, string name) =>
        ParseValue(element, Required(element, name), "an integer", XmlConvert.ToInt32);

    /// <summary>The value of an integer attribute, or <paramref name="defaultValue"/> when it is absent.</summary>
    /// <exception cref="InvalidDataException">The attribute is present and is not an integer.</exception>
    public static int IntAttribute(this XElement element, string name, int defaultValue) =>
        element.Attribute(name) is { } attribute ? ParseValue(element, attribute, "an integer", XmlConvert.ToInt32) : defaultValue;

    /// <summary>The value of a required 64-bit integer attribute.</summary>
    /// <exception cref="InvalidDataException">The attribute is absent or is not an integer.</exception>
    public static long LongAttribute(this XElement element, string name) =>
        ParseValue(element, Required(element, name), "an integer", XmlConvert.ToInt64);

    /// <summary>The value of a 64-bit integer attribute, or <paramref name="defaultValue"/> when it is absent.</summary>
    /// <exception cref="InvalidDataException">The attribute is present and is not an integer.</exception>
    public static long LongAttribute(this XElement element, string name, long defaultValue) =>
        element.Attribute(name) is { } attribute ? ParseValue(element, attribute, "an integer", XmlConvert.ToInt64) : defaultValue;

    /// <summary>The value of a required floating-point attribute.</summary>
    /// <exception cref="InvalidDataException">The attribute is absent or is not a number.</exception>
    public static double DoubleAttribute(this XElement element, string name) =>
        ParseValue(element, Required(element, name), "a number", XmlConvert.ToDouble);

    /// <summary>The value of a floating-point attribute, or <paramref name="defaultValue"/> when it is absent.</summary>
    /// <exception cref="InvalidDataException">The attribute is present and is not a number.</exception>
    public static double DoubleAttribute(this XElement element, string name, double defaultValue) =>
        element.Attribute(name) is { } attribute ? ParseValue(element, attribute, "a number", XmlConvert.ToDouble) : defaultValue;

    /// <summary>The value of a required boolean attribute. The datapack writes <c>true</c>, <c>false</c>, <c>1</c> and <c>0</c>.</summary>
    /// <exception cref="InvalidDataException">The attribute is absent or is not a boolean.</exception>
    public static bool BoolAttribute(this XElement element, string name) =>
        ParseValue(element, Required(element, name), "a boolean", XmlConvert.ToBoolean);

    /// <summary>The value of a boolean attribute, or <paramref name="defaultValue"/> when it is absent.</summary>
    /// <exception cref="InvalidDataException">The attribute is present and is not a boolean.</exception>
    public static bool BoolAttribute(this XElement element, string name, bool defaultValue) =>
        element.Attribute(name) is { } attribute ? ParseValue(element, attribute, "a boolean", XmlConvert.ToBoolean) : defaultValue;

    /// <summary>The value of a required enum attribute, which must name a member of <typeparamref name="TEnum"/> exactly.</summary>
    /// <exception cref="InvalidDataException">The attribute is absent or names no member.</exception>
    public static TEnum EnumAttribute<TEnum>(this XElement element, string name)
        where TEnum : struct, Enum =>
        ParseValue(element, Required(element, name), $"a {typeof(TEnum).Name}", ParseEnum<TEnum>);

    /// <summary>The value of an enum attribute, or <paramref name="defaultValue"/> when it is absent.</summary>
    /// <exception cref="InvalidDataException">The attribute is present and names no member.</exception>
    public static TEnum EnumAttribute<TEnum>(this XElement element, string name, TEnum defaultValue)
        where TEnum : struct, Enum =>
        element.Attribute(name) is { } attribute ? ParseValue(element, attribute, $"a {typeof(TEnum).Name}", ParseEnum<TEnum>) : defaultValue;

    private static XAttribute Required(XElement element, string name) =>
        element.Attribute(name) ?? throw new InvalidDataException($"{Location(element)}: the attribute {name} is missing.");

    private static T ParseValue<T>(XElement element, XAttribute attribute, string expected, Func<string, T> parse)
    {
        try
        {
            return parse(attribute.Value);
        }
        catch (FormatException e)
        {
            throw Malformed(element, attribute, expected, e);
        }
        catch (OverflowException e)
        {
            throw Malformed(element, attribute, expected, e);
        }
    }

    private static TEnum ParseEnum<TEnum>(string text) where TEnum : struct, Enum
    {
        if (!Enum.GetNames<TEnum>().Contains(text, StringComparer.Ordinal))
        {
            throw new FormatException($"'{text}' is not a name of {typeof(TEnum).Name}.");
        }

        return Enum.Parse<TEnum>(text);
    }

    private static InvalidDataException Malformed(XElement element, XAttribute attribute, string expected, Exception inner) =>
        new($"{Location(element)}: the attribute {attribute.Name.LocalName} has the value '{attribute.Value}', which is not {expected}.", inner);

    /// <summary>The file, the line and the element a message refers to. An element built in memory has no file or line.</summary>
    public static string Location(XElement element)
    {
        var file = Uri.TryCreate(element.BaseUri, UriKind.Absolute, out var uri) && uri.IsFile ? uri.LocalPath : "an XML document";
        var info = (IXmlLineInfo)element;
        return info.HasLineInfo()
            ? $"{file}, line {info.LineNumber}, element <{element.Name.LocalName}>"
            : $"{file}, element <{element.Name.LocalName}>";
    }
}
