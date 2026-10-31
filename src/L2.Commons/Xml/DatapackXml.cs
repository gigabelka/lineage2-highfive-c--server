// Ported from L2J Mobius CT 2.6, java/org/l2jmobius/commons/util/IXmlReader.java (parseFile: the document is parsed with validation, against the schema the file names) (MIT, Copyright (c) 2013 L2jMobius).
// See NOTICE in the repository root.
using System.Xml;
using System.Xml.Linq;
using System.Xml.Schema;

namespace L2.Commons.Xml;

/// <summary>
/// Loads a datapack XML file with the validation the reference applies. A file whose root names an XSD in its
/// <c>xsi:noNamespaceSchemaLocation</c> is checked against that schema, which is resolved next to the file; a file that names none is loaded
/// unchecked. Each schema is compiled once and shared by every file that names it.
/// </summary>
/// <remarks>
/// The reference logs a validation error and goes on with the file. The port refuses the file instead: a file that does not match its schema is a
/// broken datapack, and a default value would hide the break. The first errors are reported with their line numbers.
/// </remarks>
public static class DatapackXml
{
    private const string XsiNamespace = "http://www.w3.org/2001/XMLSchema-instance";
    private const string SchemaLocationAttribute = "noNamespaceSchemaLocation";
    private const int MaxReportedErrors = 10;

    private static readonly Dictionary<string, XmlSchemaSet> Schemas = [];
    private static readonly object SchemaGate = new();

    /// <summary>Loads the document and, when it names a schema, checks it against that schema.</summary>
    /// <param name="path">The file to load.</param>
    /// <exception cref="FileNotFoundException">The file does not exist.</exception>
    /// <exception cref="XmlException">The file is not well-formed XML.</exception>
    /// <exception cref="InvalidDataException">The file does not match its schema, or the schema it names does not exist or is malformed.</exception>
    public static XDocument Load(string path)
    {
        var schemaLocation = ReadSchemaLocation(path);
        if (schemaLocation is null)
        {
            return XDocument.Load(path, LoadOptions.SetBaseUri | LoadOptions.SetLineInfo);
        }

        var schemaPath = Path.GetFullPath(Path.Combine(Path.GetDirectoryName(Path.GetFullPath(path))!, schemaLocation));
        var errors = new List<string>();
        var settings = new XmlReaderSettings
        {
            DtdProcessing = DtdProcessing.Prohibit,
            ValidationType = ValidationType.Schema,
            Schemas = SchemaSet(schemaPath, path),
        };
        settings.ValidationEventHandler += (_, args) => errors.Add(Describe(args));

        using var reader = XmlReader.Create(path, settings);
        var document = XDocument.Load(reader, LoadOptions.SetBaseUri | LoadOptions.SetLineInfo);
        if (errors.Count > 0)
        {
            throw new InvalidDataException(Report(path, schemaPath, errors));
        }

        return document;
    }

    /// <summary>The schema location the root element names, or null when it names none.</summary>
    private static string? ReadSchemaLocation(string path)
    {
        using var reader = XmlReader.Create(path, new XmlReaderSettings { DtdProcessing = DtdProcessing.Prohibit });
        reader.MoveToContent();
        return reader.GetAttribute(SchemaLocationAttribute, XsiNamespace);
    }

    /// <summary>The compiled schema at <paramref name="schemaPath"/>, read once and kept for the process.</summary>
    /// <exception cref="InvalidDataException">The schema does not exist or does not compile.</exception>
    private static XmlSchemaSet SchemaSet(string schemaPath, string path)
    {
        lock (SchemaGate)
        {
            if (Schemas.TryGetValue(schemaPath, out var compiled))
            {
                return compiled;
            }

            if (!File.Exists(schemaPath))
            {
                throw new InvalidDataException($"{path} names the schema {schemaPath}, which does not exist.");
            }

            var schemas = new XmlSchemaSet();
            try
            {
                schemas.Add(string.Empty, schemaPath);
                schemas.Compile();
            }
            catch (XmlSchemaException e)
            {
                throw new InvalidDataException($"The schema {schemaPath} is malformed: {e.Message}", e);
            }

            Schemas.Add(schemaPath, schemas);
            return schemas;
        }
    }

    private static string Describe(ValidationEventArgs args) =>
        args.Exception is null
            ? args.Message
            : $"line {args.Exception.LineNumber}, column {args.Exception.LinePosition}: {args.Message}";

    private static string Report(string path, string schemaPath, List<string> errors)
    {
        var shown = errors.Take(MaxReportedErrors).Select(error => "  " + error);
        var more = errors.Count > MaxReportedErrors ? $"{Environment.NewLine}  and {errors.Count - MaxReportedErrors} more" : string.Empty;
        return $"{path} does not match {schemaPath}:{Environment.NewLine}{string.Join(Environment.NewLine, shown)}{more}";
    }
}
